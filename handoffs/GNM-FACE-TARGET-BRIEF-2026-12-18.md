# Brief for a session on the owner's PC: a GNM target head for a fitted face

Written 2026-12-18 by the cloud session (claude/nifty-rubin-bv3yur), for the owner's asks: "Review of this would be
helpful to our characters and creation workflow: https://google.github.io/GNM/" and then "Try it on one All-Star".

GNM is Google's parametric model of the head (face, neck, eyes, teeth, tongue; no hair or body), with a pipeline
that turns one photo into a 3D head. Code and models are Apache 2.0: https://github.com/google/gnm. The question
for the game is narrow: is a GNM head a better or faster **target** for a face fit than what the nine fitted
All-Stars used? Janelle Pierzina, Xavier Prather and Jun Song have no fitted face yet.

## What the cloud session did

It ran GNM on Janelle's cast portrait (`Assets/Gamesim/Resources/Portraits/Glamour/janelle-pierzina.png`), and on
Dan Gheesling's as a control, because he is smiling broadly and already has a fitted face.

- **It runs on a plain machine.** About three minutes a fit on four CPU cores, no GPU, after a 3.5 GB model
  download.
- **GNM's default lens setting is wrong for the cast portraits.** It assumes a wide lens; the portraits are tight
  crops of studio shots. The default gives a wide face with shrunken features. Over the face, laid over each
  other rigidly, the head moved by this much between lens settings (`--focal-scale`):

  | Settings compared | Distance (RMS) |
  | --- | --- |
  | 1 (GNM's default) and 3 | 4.9 mm |
  | 3 and 6 | 1.5 mm |
  | 6 and 12 | 0.6 mm |

  The scripts default to 6.
- **The heads are distinct.** Janelle's is 2.2 mm RMS from GNM's average head and 4.3 mm from Dan's.
- **A smile mostly did not carry into the shape.** Dan's portrait shows teeth and his neutral head has a closed,
  unsmiling mouth. Across the ten heads fitted in all, the neutral mouth is not wider where the smile stretches the
  mouth more (correlation 0.19). It is somewhat wider where the lips are further apart in the photo (0.55), which
  rests on one wide-open smile, so treat a mouth fitted from such a portrait with care.

Not established: how **accurate** a head is. There is one photo a person and no measured head to check against, so
the result is stable and plausible, not proven. What hair hides (skull, forehead edge, an ear) is GNM's guess.

## The cross-check on the nine fitted All-Stars

The owner then asked whether GNM agrees with the nine faces already fitted. The cloud session fitted all nine
portraits at lens setting 6. Every fit landed on its face, through a cap, a tilted head and heavy hair, in about three
minutes each.

The check itself is rough, because the game's heads cannot be built in the cloud. For eleven sliders with a plain
size meaning (Face width, Jaw width, Chin, Chin depth, Nose size, Nose width, Nose projection, Mouth width, Lip
fullness, Eye size, Eye spacing) and every pair of people of the same race, it asked whether the person with the
higher slider value in `LibraryLooks.txt` also has the larger matching measurement on their GNM head. The sliders
and measurements were fixed before any result was looked at.

- **Result: no clear agreement.** 78 of 134 pairs agree (58%; chance is 50%). Handing the GNM heads round at random
  within each race does as well or better in 18% of arrangements.
- **By slider:** Chin 12 of 15, Nose size 10 of 15, Jaw width 9 of 13 and Nose projection 9 of 14 lean towards
  agreement. Face width 7 of 13, Chin depth 7 of 14, Nose width 7 of 14, Lip fullness 5 of 9 and Eye size 5 of 11 are
  at chance. Mouth width 4 of 13 leans the other way. Eye spacing has only 3 pairs.
- **It does not say which side is off.** The sliders overlap, so one slider is not one measurement: a fit can widen
  a jaw with Jaw width, Jawline or Face width. Some eye, mouth and lip values were also changed after the fits
  (pull requests 92 and 93), and nine people are few.

One thing to ask of the present fits while the control is run. Four of the five fitted men have Face width at .85
to 1.00, two of them at the slider's end, with Eye size well below the house value and Nose size and Mouth width
mostly at or below theirs; the four women do not. A wide face with small features is also what GNM produced under
its wrong default lens. That may be coincidence, or what the house's stylised head needs, but it is worth knowing
what camera the present references assumed.

The owner has the outputs of the Janelle trial as `gnm-trial-janelle.zip` (sent 18 December). They are made from
real people's portraits and are not in this repository; nor are the nine heads of the cross-check.

## Why the rest has to be on the PC

The slider fit needs the UMA bodies, which no clone of this repository holds, and the fitter and targets behind
the nine fitted faces, which are not in it either. The cloud session does not know what target those fits used
or what form the fitter takes one in.

## The steps

1. **Install GNM** under Python 3.12 or 3.13, as the head of `ArtSource/characters/bb_gnm_fit_portrait.py` says.
   GNM's own README lists what its renderer needs on Windows (LLVM). The cloud session ran it on Linux only, against
   commit b475959, with the models from Hugging Face.
2. **Fit Janelle at two lens settings,** into folders outside the repository (the scripts refuse one inside it):

   ```bash
   python ArtSource/characters/bb_gnm_fit_portrait.py <private>/gnm-6x  Assets/Gamesim/Resources/Portraits/Glamour/janelle-pierzina.png
   python ArtSource/characters/bb_gnm_fit_portrait.py <private>/gnm-12x Assets/Gamesim/Resources/Portraits/Glamour/janelle-pierzina.png --focal-scale 12
   python ArtSource/characters/bb_gnm_compare_heads.py 6x=<private>/gnm-6x/janelle-pierzina 12x=<private>/gnm-12x/janelle-pierzina average=average
   python ArtSource/characters/bb_gnm_render_views.py <private>/janelle-sheet.png <private>/gnm-6x/janelle-pierzina/head_neutral.obj --portrait Assets/Gamesim/Resources/Portraits/Glamour/janelle-pierzina.png --overlay <private>/gnm-6x/janelle-pierzina/overlay.png
   ```

   The two settings should sit within about a millimetre RMS. `head_neutral.obj` of the 6 fit is the target.
3. **Fit the game's face sliders to it** the way the nine were fitted: the face-fit export's sweep of the female
   race (`UmaFaceFitExport`), the slider fit against the target, the read-back in Unity. The GNM head and the UMA
   head are different meshes, so they need laying into correspondence first. GNM names its regions (`hockey_mask`
   is the face; ears, eyes, lips, brows and more are vertex groups) and `landmarks68.json` holds the 68 standard
   face landmarks, which is enough to start from.
4. **Run the control.** Fit Dan's portrait the same way and compare his GNM head with the target his fit of
   18 November used, or fit the sliders to it and compare with his values on main. This is the comparison the
   cross-check above could not make, and it also answers the question about Face width.
5. **Report to the owner** with the sheets and the time each way took. If Janelle's fitted face is to land, it
   lands as the others did: her look's values, her `LibraryLooks.txt` line, the pins, and the check that her lips
   stay closed at rest.

## The owner's decision

Whether a GNM head becomes the target for Xavier and Jun as well. If it is not clearly better than the present way
for the time it takes, drop it: nothing in the game depends on it, and the three scripts can be deleted.

## Rules

- Everything the scripts write is made from a real person's portrait. It stays out of this public repository, with
  the other private All-Star material.
- GNM's licence covers GNM. It gives no rights in a portrait or in a person's likeness.
