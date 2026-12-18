"""Compares neutral GNM heads: face measurements in millimetres, and how far apart the faces are.

    python ArtSource/characters/bb_gnm_compare_heads.py <label>=<fit folder> [<label>=<fit folder> ...]

Plain Python with GNM installed (see bb_gnm_fit_portrait.py). Each folder is one bb_gnm_fit_portrait.py wrote; it
reads head_neutral.npy from it. The word "average" in place of a folder stands for GNM's average head (identity
zero). It prints to the terminal and writes nothing.

The first head is the reference for the distances. A distance is taken over the face region only (GNM's
hockey_mask vertex group, 4,592 of the 17,821 vertices) after the two faces are laid over each other rigidly, so
it measures shape, not where a head sits.

What the numbers are for:
  - the same portrait at two lens settings (--focal-scale 6 and 12): under about 1 mm RMS means the lens setting is
    no longer deciding the head;
  - two people: several millimetres;
  - one head against "average": how far the person is from GNM's average face.
"""
import os
import sys


def main():
    if len(sys.argv) < 3 or any('=' not in a for a in sys.argv[1:]):
        sys.exit(__doc__)

    import numpy as np
    from gnm.prediction import gnm_loader
    from gnm.shape import gnm_landmarks
    from gnm.shape import gnm_numpy

    model = gnm_loader.load_gnm_from_remote(
        gnm_numpy.GNM, version=gnm_numpy.GNMMajorVersion.V4, variant=gnm_numpy.GNMVariant.HEAD,
        source=gnm_numpy.GNMRemoteSource.HUGGING_FACE)
    sparse68 = gnm_landmarks.load_landmarks(gnm_landmarks.GNMLandmarksType.HEAD_SPARSE_68)
    face = np.asarray(model.vertex_group_mask('hockey_mask')).astype(bool)

    def measures(vertices):
        p = (vertices[sparse68.indices] * sparse68.weights[..., None]).sum(axis=1) * 1000.0

        def apart(a, b):
            return float(np.linalg.norm(p[a] - p[b]))
        eye_line = (p[36] + p[45]) / 2
        return {
            'face width at the cheeks (1-15)': apart(1, 15),
            'jaw width (4-12)': apart(4, 12),
            'chin width (6-10)': apart(6, 10),
            'nose bridge to chin (27-8)': apart(27, 8),
            'outer eye corners (36-45)': apart(36, 45),
            'nose length (27-33)': apart(27, 33),
            'nose width (31-35)': apart(31, 35),
            'nose tip ahead of the eye line': float(np.linalg.norm(p[30] - eye_line)),
            'mouth width (48-54)': apart(48, 54),
            'jaw width / cheek width': apart(4, 12) / apart(1, 15),
            'bridge to chin / cheek width': apart(27, 8) / apart(1, 15),
        }

    def laid_over(source, target):
        """source moved onto target by the best rotation and shift (no scaling)."""
        cs, ct = source.mean(axis=0), target.mean(axis=0)
        u, _, vt = np.linalg.svd((source - cs).T @ (target - ct))
        flip = np.sign(np.linalg.det(u @ vt))
        return (source - cs) @ (u @ np.diag([1, 1, flip]) @ vt) + ct

    heads = []
    for argument in sys.argv[1:]:
        label, _, folder = argument.partition('=')
        if folder == 'average':
            vertices = model(identity=np.zeros(len(model.identity_names)),
                             expression=np.zeros(len(model.expression_names)),
                             rotations=np.zeros((len(model.joint_names), 3)), translation=np.zeros(3))
        else:
            vertices = np.load(os.path.join(folder, 'head_neutral.npy'))
        heads.append((label, np.asarray(vertices, np.float64)))

    table = [(label, measures(vertices)) for label, vertices in heads]
    names = list(table[0][1])
    width = max(len(name) for name in names)
    column = max(12, *(len(label) + 2 for label, _ in table))
    print(' ' * width + ''.join(f'{label:>{column}}' for label, _ in table))
    for name in names:
        ratio = '/' in name
        print(f'{name:<{width}}' + ''.join(f'{m[name]:>{column}.3f}' if ratio else f'{m[name]:>{column}.1f}'
                                           for _, m in table))

    reference_label, reference = heads[0]
    print(f'\nFace-region distance from {reference_label}, mm:')
    for label, vertices in heads[1:]:
        d = np.linalg.norm(laid_over(vertices[face], reference[face]) - reference[face], axis=1) * 1000.0
        print(f'  {label:>{column}}: RMS {np.sqrt((d ** 2).mean()):.2f}   median {np.median(d):.2f}'
              f'   95th percentile {np.percentile(d, 95):.2f}   largest {d.max():.2f}')


if __name__ == '__main__':
    main()
