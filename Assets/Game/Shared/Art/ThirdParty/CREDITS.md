# Third-party art: sources and licences

Every file under `ThirdParty/PolyHaven/` comes from **Poly Haven** (https://polyhaven.com) and is **CC0 1.0** (public domain):
free for commercial use, including on Steam, no attribution required. We credit Poly Haven anyway, in the in-game credits
(`Assets/Game/Shared/Resources/TheWayOut/Credits.txt`). Licence checked on https://polyhaven.com/license on 2026-12-18.

**Rule for this folder:** add a row here at the moment you import a file. Only CC0 or CC-BY files go in. Anything CC-BY
must also get its exact credit line in `Credits.txt` (title, author, link, licence, "Modified" if changed).
NonCommercial (NC), NoDerivatives (ND) and ShareAlike (SA) licences are not allowed.

| Folder | Poly Haven asset | Link | Licence | What we changed | Used for |
|---|---|---|---|---|---|
| `Surfaces/asphalt_02` | Asphalt 02 | https://polyhaven.com/a/asphalt_02 | CC0 | Packed AO/roughness/metal into one mask; smoothness raised for a wet look | Road (01), street (02) |
| `Surfaces/brown_mud_02` | Brown Mud 02 | https://polyhaven.com/a/brown_mud_02 | CC0 | Mask packed; smoothness raised (wet) | Verge, ditch, shoulder (01) |
| `Surfaces/forest_leaves_04` | Forest Leaves 04 | https://polyhaven.com/a/forest_leaves_04 | CC0 | Mask packed | Forest floor (01) |
| `Surfaces/pine_bark` | Pine Bark | https://polyhaven.com/a/pine_bark | CC0 | Mask packed, 1k | Tree trunks, logs, stumps (01) |
| `Surfaces/mossy_rock` | Mossy Rock | https://polyhaven.com/a/mossy_rock | CC0 | Mask packed, 1k | Rocks (01) |
| `Foliage/SpruceBranch` | Fir Tree 01 (twig texture) | https://polyhaven.com/a/fir_tree_01 | CC0 | Four sprigs cut out of the twig atlas into a 2 x 2 atlas, colour bled under the alpha | Spruce branches (01) |
| `Foliage/FernFrond` | Fern 02 (leaf texture) | https://polyhaven.com/a/fern_02 | CC0 | One frond cut out | Ferns (01) |
| `Foliage/GrassTuft` | Grass Medium 01 (texture) | https://polyhaven.com/a/grass_medium_01 | CC0 | One tuft cut out | Verge grass (01) |
| `Surfaces/floor_tiles_08` | Floor Tiles 08 | https://polyhaven.com/a/floor_tiles_08 | CC0 | Mask packed | Hospital / institutional floors |
| `Surfaces/white_plaster_02` | White Plaster 02 | https://polyhaven.com/a/white_plaster_02 | CC0 | Mask packed | Hospital walls |
| `Surfaces/concrete_floor_worn_001` | Concrete Floor Worn 001 | https://polyhaven.com/a/concrete_floor_worn_001 | CC0 | Mask packed | Concrete (police station, utility areas) |
| `Surfaces/beige_wall_001` | Beige Wall 001 | https://polyhaven.com/a/beige_wall_001 | CC0 | Mask packed, 1k | Painted walls (homes) |
| `Surfaces/brown_planks_04` | Brown Planks 04 | https://polyhaven.com/a/brown_planks_04 | CC0 | Mask packed, 1k | Wood |
| `Surfaces/dark_wooden_planks` | Dark Wooden Planks | https://polyhaven.com/a/dark_wooden_planks | CC0 | Mask packed, 1k | Dark wood |
| `Surfaces/poly_wool_herringbone` | Poly Wool Herringbone | https://polyhaven.com/a/poly_wool_herringbone | CC0 | Mask packed, 1k | Upholstery, car seat cloth |
| `Surfaces/cotton_jersey` | Cotton Jersey | https://polyhaven.com/a/cotton_jersey | CC0 | Mask packed, 1k | Bedding |

Mask format (`*_MaskMS.png`): R = metallic, G = ambient occlusion, A = smoothness (1 - roughness). Normal maps are OpenGL (Unity) style.

CC0 legal code: https://creativecommons.org/publicdomain/zero/1.0/
