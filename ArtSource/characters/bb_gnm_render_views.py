"""Renders GNM heads to a contact sheet, for judging a target head by eye. Plain Python with NumPy and Pillow.

One head beside its portrait, from the front, three-quarter and side:

    python ArtSource/characters/bb_gnm_render_views.py <out.png> <head.obj> --portrait <portrait.png> [--overlay <overlay.png>]

Several heads front-on in one strip at one scale (the same portrait under different lens settings, say):

    python ArtSource/characters/bb_gnm_render_views.py <out.png> --strip "6x=<a/head_neutral.obj>" "12x=<b/head_neutral.obj>"

The heads are the OBJ files bb_gnm_fit_portrait.py writes. The renderer is a plain z-buffer (orthographic, one soft
light), so a sheet does not depend on GNM's own renderer. <out.png> must be outside this repository, as the fit's
output is: a sheet is made from a real person's portrait.
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

SIZE = 512
BACKGROUND = 238
CLAY = np.array([222, 196, 178])
LIGHT = np.array([0.35, 0.35, 0.87])


def repository_root():
    folder = os.path.dirname(os.path.abspath(__file__))
    while True:
        if os.path.exists(os.path.join(folder, '.git')):
            return folder
        parent = os.path.dirname(folder)
        if parent == folder:
            return None
        folder = parent


def refuse_inside_repository(path, what):
    root = repository_root()
    full = os.path.realpath(path)
    if root and (full == os.path.realpath(root) or full.startswith(os.path.realpath(root) + os.sep)):
        sys.exit(f'{what} {path!r} is inside the repository ({root}). What this writes is made from a real '
                 f"person's portrait and must stay out of git: pick a path outside the repository.")


def read_obj(path):
    vertices, faces = [], []
    with open(path) as f:
        for line in f:
            if line.startswith('v '):
                vertices.append([float(x) for x in line.split()[1:4]])
            elif line.startswith('f '):
                faces.append([int(x.split('/')[0]) - 1 for x in line.split()[1:4]])
    return np.array(vertices), np.array(faces)


def rotation_y(degrees):
    a = np.radians(degrees)
    return np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])


def render(vertices, faces, yaw, scale, size=SIZE):
    """One view of the head, turned yaw degrees about the vertical, at scale pixels per metre."""
    centre = (vertices.min(axis=0) + vertices.max(axis=0)) / 2
    v = (vertices - centre) @ rotation_y(yaw).T
    x = v[:, 0] * scale + size / 2
    y = size / 2 - v[:, 1] * scale
    z = v[:, 2]
    corners = v[faces]
    normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    normal = normal / np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
    shade = 0.30 + 0.70 * np.clip(normal @ LIGHT, 0, 1)
    image = np.full((size, size, 3), BACKGROUND, np.uint8)
    depth = np.full((size, size), -np.inf)
    for i in np.flatnonzero(normal[:, 2] > 0):  # triangles facing the camera
        a, b, c = faces[i]
        xs, ys = np.array([x[a], x[b], x[c]]), np.array([y[a], y[b], y[c]])
        x0, x1 = max(int(np.floor(xs.min())), 0), min(int(np.ceil(xs.max())), size - 1)
        y0, y1 = max(int(np.floor(ys.min())), 0), min(int(np.ceil(ys.max())), size - 1)
        if x0 > x1 or y0 > y1:
            continue
        area = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(area) < 1e-12:
            continue
        px, py = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / area
        w1 = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / area
        w2 = 1 - w0 - w1
        zz = w0 * z[a] + w1 * z[b] + w2 * z[c]
        window = (slice(y0, y1 + 1), slice(x0, x1 + 1))
        inside = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (zz > depth[window])
        if inside.any():
            depth[window][inside] = zz[inside]
            image[window][inside] = CLAY * shade[i]
    return image


def height_scale(vertices):
    return SIZE * 0.86 / (vertices.max(axis=0) - vertices.min(axis=0))[1]


def photo(path):
    return np.asarray(Image.open(path).convert('RGB').resize((SIZE, SIZE)))


def main():
    parser = argparse.ArgumentParser(description='Render GNM heads to a contact sheet.')
    parser.add_argument('out', help='the sheet to write, outside the repository')
    parser.add_argument('head', nargs='?', help='a head OBJ, for the three-view sheet')
    parser.add_argument('--portrait', help='the portrait the head was fitted to (first panel)')
    parser.add_argument('--overlay', help="the fit's overlay.png (second panel)")
    parser.add_argument('--strip', nargs='+', metavar='LABEL=HEAD.obj',
                        help='instead: these heads front-on in one strip, all at the first one\'s scale')
    args = parser.parse_args()
    refuse_inside_repository(args.out, 'The sheet')
    if bool(args.head) == bool(args.strip):
        sys.exit('Give either one head OBJ or --strip with labelled heads.')

    panels, labels = [], []
    if args.strip:
        scale = None
        for item in args.strip:
            label, _, path = item.partition('=')
            if not path:
                sys.exit(f'--strip takes LABEL=HEAD.obj, got {item!r}.')
            vertices, faces = read_obj(path)
            scale = scale or height_scale(vertices)
            panels.append(render(vertices, faces, 0, scale))
            labels.append(label)
    else:
        vertices, faces = read_obj(args.head)
        if args.portrait:
            panels.append(photo(args.portrait))
            labels.append('Portrait')
        if args.overlay:
            panels.append(photo(args.overlay))
            labels.append('GNM head over the portrait')
        scale = height_scale(vertices)
        for yaw, label in ((0, 'GNM head, neutral, front'), (-35, 'three-quarter'), (-90, 'side')):
            panels.append(render(vertices, faces, yaw, scale))
            labels.append(label)

    sheet = Image.fromarray(np.concatenate(panels, axis=1))
    draw = ImageDraw.Draw(sheet)
    for i, label in enumerate(labels):
        draw.rectangle([i * SIZE, 0, i * SIZE + 8 + 7 * len(label), 18], fill=(255, 255, 255))
        draw.text((i * SIZE + 4, 3), label, fill=(20, 20, 20))
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    sheet.save(args.out)
    print(f'{len(panels)} panels -> {args.out}')


if __name__ == '__main__':
    main()
