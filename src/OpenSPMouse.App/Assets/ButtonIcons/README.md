# Default Fusion button pictograms

The `fusion-*.png`, `mitcad-*.png`, and `generic-*.png` files are original 96 × 96 transparent LCD pictograms.
They use geometric cues for common views, sketch tools, core Solid tools,
two 90° view-roll directions, mouse click/scroll actions, and the common
Undo, Redo, Copy, Paste, Cut, and Save editing actions.
The other Fusion toolbar tools use original geometric badges with short letter
marks. No Autodesk, Fusion, 3Dconnexion, or other vendor artwork is included.
The adjacent LCD label gives the full command name. The held-view **bottom**,
**back**, and **left** pictograms use larger directional shapes for the 12-pixel
secondary-icon slot on base-key mappings.

To the extent contributors hold copyright or related rights in these PNG
artworks, they dedicate those rights under [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/legalcode.en).
This dedication makes no warranty about rights held by anyone else.

`Generate-ButtonIcons.ps1`, `Generate-ToolIcons.ps1`, and
`Generate-GenericIcons.ps1` are the editable sources.
`Generate-ToolIcons.ps1` reads `fusion-tools.tsv` and `mitcad-tabs.tsv`; the latter
supplies the additional MitCad workspace pictograms. The Fusion manifest also
lists friendly names used by the action picker. MitCad's manifest includes
distinct two-letter marks for compact tools that share similar names. Run either generator from any directory with PowerShell
on Windows to regenerate its PNGs. The generators are GPL-3.0-only under the
repository's code license.
