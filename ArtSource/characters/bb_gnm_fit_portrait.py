"""Fits a GNM head (Google's parametric head model) to a cast portrait: one photo in, one 3D target head out.

    python ArtSource/characters/bb_gnm_fit_portrait.py <out_root> <portrait.png> [<portrait.png> ...] [--focal-scale 6]

Plain Python 3.12 or 3.13, not Blender. It needs GNM installed with its prediction extras:

    git clone https://github.com/google/gnm && cd gnm && pip install -e ".[predict-all]"

The first run downloads about 3.5 GB of models from Hugging Face. A fit takes about three minutes on four CPU
cores; no GPU is needed. Tested at google/gnm commit b475959 (17 December 2026).

For each portrait it writes a folder <out_root>/<portrait name>/ holding:

    overlay.png        the fitted head drawn over the portrait
    identity.png       GNM's own render of the head with a neutral expression
    head_neutral.obj   THE TARGET: identity only (no expression, no pose), metres, GNM model space
    head_neutral.npy   the same vertices, float32 (17,821 x 3), for bb_gnm_compare_heads.py
    head_posed.obj     the head as it sits in the photo
    params.npz         identity (253), expression (383), rotations (4 x 3 axis-angle), translation (3)
    landmarks68.json   the 68 standard face landmarks on the neutral head, millimetres
    fit.json           what was run: the portrait's name, the lens setting, the model presets

<out_root> must be OUTSIDE this repository, and the script refuses one inside it: everything it writes is made
from a real person's portrait, and this repository is public.

--focal-scale is the camera's focal length as a multiple of the image's longer side. GNM's own default is 1 (a wide
lens, about 53 degrees across). The cast portraits are tight crops of studio shots, so 1 distorts the head badly:
a wide face with shrunken features. The default here is 6. Fit once more at 12 and compare with
bb_gnm_compare_heads.py; the two should sit within about a millimetre over the face.

The pipeline below is adapted from gnm/prediction/examples/fit_gnm_to_image.py in https://github.com/google/gnm
(Copyright 2026 Google LLC, Apache License 2.0). Changes: the lens setting, Hugging Face as the model source, and
saving the parameters, meshes and landmarks instead of only an overlay image.
"""
import argparse
import json
import os
import sys
import time

GNM_COMMIT = 'b475959'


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
                 f"person's portrait and must stay out of git: pick a folder outside the repository.")


def write_obj(path, vertices, triangles):
    with open(path, 'w') as f:
        for v in vertices:
            f.write(f'v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n')
        for t in triangles + 1:
            f.write(f'f {t[0]} {t[1]} {t[2]}\n')


def main():
    parser = argparse.ArgumentParser(description='Fit a GNM head to each portrait.')
    parser.add_argument('out_root', help='folder OUTSIDE the repository; one sub-folder per portrait')
    parser.add_argument('portraits', nargs='+', help='portrait images (one face each)')
    parser.add_argument('--focal-scale', type=float, default=6.0,
                        help="focal length as a multiple of the image's longer side (default 6; GNM's own is 1)")
    args = parser.parse_args()
    refuse_inside_repository(args.out_root, 'The output folder')
    if args.focal_scale <= 0:
        sys.exit('--focal-scale must be above 0.')
    for portrait in args.portraits:
        if not os.path.isfile(portrait):
            sys.exit(f'No such portrait: {portrait}')

    # Imported here so the checks above answer at once, before TensorFlow and JAX load.
    import mediapy as media
    import numpy as np
    from gnm.prediction import gnm_loader
    from gnm.prediction.fitter import collection as collection_module
    from gnm.prediction.fitter import first_order_fitter
    from gnm.prediction.fitter import forward
    from gnm.prediction.fitter import parameters as parameters_module
    from gnm.prediction.fitter import sample_data_loader
    from gnm.prediction.fitter.losses import face_losses
    from gnm.prediction.fitter.processors import box as box_processor
    from gnm.prediction.fitter.processors import gmr as gmr_processor
    from gnm.prediction.fitter.processors import intrinsics
    from gnm.prediction.fitter.processors import landmark_weights
    from gnm.prediction.fitter.processors import landmarks as landmarks_processor
    from gnm.prediction.fitter.processors import pipeline as pipeline_module
    from gnm.prediction.fitter.processors import pnp_initializer
    from gnm.prediction.fitter.scenarios import collection_builder
    from gnm.prediction.fitter.scenarios import presets
    from gnm.prediction.fitter.scenarios import scenario
    from gnm.prediction.fitter.visualization import gnm_mesh
    from gnm.prediction.models import catalog
    from gnm.prediction.predictors import gmr
    from gnm.prediction.predictors import landmarks
    from gnm.prediction.predictors.detectors import iterative_detector
    from gnm.shape import gnm_jax
    from gnm.shape import gnm_landmarks
    from gnm.shape import gnm_numpy

    v4, head, source = gnm_numpy.GNMMajorVersion.V4, gnm_numpy.GNMVariant.HEAD, gnm_numpy.GNMRemoteSource.HUGGING_FACE
    started = time.time()
    landmark_model = landmarks.LandmarkModel.from_remote(
        version=v4, variant=head, preset=catalog.LandmarkModelPreset.VIT_LARGE, source=source)
    gmr_model = gmr.GMRModel.from_remote(
        version=v4, variant=head, preset=catalog.GMRModelPreset.VIT_LARGE,
        signature='inference_with_camera_to_image', source=source)
    gnm_np = gnm_loader.load_gnm_from_remote(gnm_numpy.GNM, version=v4, variant=head, source=source)
    gnm_jnp = gnm_jax.GNM.from_gnm(gnm_np)
    sparse68 = gnm_landmarks.load_landmarks(gnm_landmarks.GNMLandmarksType.HEAD_SPARSE_68)
    triangles = np.asarray(gnm_np.triangles)
    left = np.asarray(gnm_np.vertex_group_mask('left')).astype(bool)
    face = np.asarray(gnm_np.vertex_group_mask('hockey_mask')).astype(bool)
    print(f'models loaded in {time.time() - started:.0f}s', flush=True)

    for portrait in args.portraits:
        out_dir = os.path.join(args.out_root, os.path.splitext(os.path.basename(portrait))[0])
        os.makedirs(out_dir, exist_ok=True)
        sample = sample_data_loader.load_sample(portrait)
        detector = iterative_detector.IterativeDetector(model=landmark_model)
        builder = collection_builder.CollectionBuilder.from_scenario(
            scenario.Scenario.SINGLE_PERSON_IMAGE, gnm_np=gnm_np, image_processor=sample.image_processor)
        fitter = first_order_fitter.FirstOrderFitter(
            stages=presets.single_image_preset(),
            forward_fn=lambda parameters, collection: forward.landmark_fitting_forward(
                gnm_jnp=gnm_jnp, parameters=parameters, collection=collection),
            losses=face_losses.build_face_loss(gnm_np=gnm_np),
            verbose=False,
        )
        pipeline = pipeline_module.ProcessorPipeline(processors=(
            builder.processors[0],  # loads the image
            box_processor.IndependentImageBoxProcessor(detector=detector),
            landmarks_processor.DenseLandmarksProcessor(model=landmark_model, refinement_steps=0),
            *builder.processors[1:],  # seeds the default GNM and camera parameters
            landmark_weights.OutOfFrameWeightsProcessor(),
            intrinsics.IntrinsicsFromImageSizeProcessor(focal_scale=args.focal_scale),
            gmr_processor.GMRProcessor(model=gmr_model, gnm_np=gnm_np),
            pnp_initializer.GNMPnPInitializer(gnm_np=gnm_np),
            fitter,
        ))
        started = time.time()
        observations, fitted = pipeline.process(
            collection_module.Collection(), parameters_module.FittingParameters())
        seconds = time.time() - started

        # One person, one frame, one view: take the first of each batch axis.
        def first(parameter, tail):
            value = np.asarray(parameter.value, np.float64)
            return value.reshape((-1,) + value.shape[-tail:])[0]
        identity, expression = first(fitted.gnm.identity, 1), first(fitted.gnm.expression, 1)
        rotations, translation = first(fitted.gnm.rotations, 2), first(fitted.gnm.translation, 1)
        np.savez(os.path.join(out_dir, 'params.npz'), identity=identity, expression=expression,
                 rotations=rotations, translation=translation)

        neutral = np.asarray(gnm_np(identity=identity, expression=np.zeros_like(expression),
                                    rotations=np.zeros_like(rotations), translation=np.zeros(3)), np.float64)
        posed = np.asarray(gnm_np(identity=identity, expression=expression, rotations=rotations,
                                  translation=translation), np.float64)
        write_obj(os.path.join(out_dir, 'head_neutral.obj'), neutral, triangles)
        write_obj(os.path.join(out_dir, 'head_posed.obj'), posed, triangles)
        np.save(os.path.join(out_dir, 'head_neutral.npy'), neutral.astype(np.float32))

        points = (neutral[sparse68.indices] * sparse68.weights[..., None]).sum(axis=1) * 1000.0
        with open(os.path.join(out_dir, 'landmarks68.json'), 'w') as f:
            json.dump({
                'what': 'The 68 standard face landmarks on the neutral GNM head (identity only: no expression, '
                        'no pose), in millimetres, in GNM model space.',
                'axes': {
                    'x': "towards the head's " + ('left' if neutral[left][:, 0].mean() > neutral[~left][:, 0].mean() else 'right'),
                    'y': 'up',
                    'z': 'forward, out of the face' if neutral[face][:, 2].mean() > neutral[:, 2].mean() else 'backward',
                },
                'landmarks_mm': np.round(points, 3).tolist(),
            }, f, indent=1)
        with open(os.path.join(out_dir, 'fit.json'), 'w') as f:
            json.dump({
                'portrait': os.path.basename(portrait),
                'focal_scale': args.focal_scale,
                'gnm': 'GNM v4 Head, 17,821 vertices',
                'gnm_commit_tested': GNM_COMMIT,
                'models': 'GLR vit_large, GMR vit_large (inference_with_camera_to_image), '
                          'FirstOrderFitter single_image_preset',
                'fit_seconds': round(seconds),
            }, f, indent=1)

        for name, visualizer in (('overlay.png', gnm_mesh.GNMMeshVisualizer(gnm_np=gnm_np)),
                                 ('identity.png', gnm_mesh.GNMMeshVisualizer.for_identity(gnm_np))):
            try:
                rendered = visualizer.visualize(observations, fitted)  # (people, frames, views, height, width, 3)
                media.write_image(os.path.join(out_dir, name), np.asarray(rendered[0, 0, 0]))
            except Exception as error:  # a failed picture must not lose a three-minute fit
                print(f'  {name} was not rendered: {type(error).__name__}: {error}', flush=True)
            finally:
                visualizer.close()
        print(f'{os.path.basename(portrait)}: fitted in {seconds:.0f}s at focal scale {args.focal_scale:g} -> {out_dir}',
              flush=True)
        # A fit that leans on extreme identity values is the sign of a wrong lens setting.
        print(f'  identity values: mean size {np.abs(identity).mean():.2f}, largest {np.abs(identity).max():.2f}',
              flush=True)


if __name__ == '__main__':
    main()
