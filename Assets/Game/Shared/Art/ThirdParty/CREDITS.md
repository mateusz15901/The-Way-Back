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
| `Props/bleach_bottle` | Bleach Bottle (model) | https://polyhaven.com/a/bleach_bottle | CC0 | FBX + 1k maps, mask packed | Bleach on the table (07) |
| `Props/cardboard_box_01` | Cardboard Box 01 (model) | https://polyhaven.com/a/cardboard_box_01 | CC0 | FBX + 1k maps, mask packed | Box by the dresser (07) |
| `Props/painted_wooden_chair_02` | Painted Wooden Chair 02 (model) | https://polyhaven.com/a/painted_wooden_chair_02 | CC0 | FBX + 1k maps, mask packed | Chair in Jack's room (07) |
| `Props/plastic_bottle_gallon` | Plastic Bottle Gallon (model) | https://polyhaven.com/a/plastic_bottle_gallon | CC0 | FBX + 1k maps, mask packed | Water jugs (07) |
| `Props/trashbag` | Trashbag (model) | https://polyhaven.com/a/trashbag | CC0 | FBX + 1k maps, mask packed | Bin bag (07) |
| `Props/wooden_bucket_01` | Wooden Bucket 01 (model) | https://polyhaven.com/a/wooden_bucket_01 | CC0 | FBX + 1k maps, mask packed | Bucket in the corner (07) |
| `Props/wooden_table_02` | Wooden Table 02 (model) | https://polyhaven.com/a/wooden_table_02 | CC0 | FBX + 1k maps, mask packed | Table in Jack's room (07) |
| `Props/small_plastic_torch` | Small Plastic Torch (model) | https://polyhaven.com/a/small_plastic_torch | CC0 | FBX + 1k maps, mask packed | The torch Jack picks up (07) |
| `Props/rubber_boots` | Rubber Boots (model) | https://polyhaven.com/a/rubber_boots | CC0 | FBX + 1k maps, mask packed | Wellies under the coats (07) |
| `Props/standing_picture_frame_01` | Standing Picture Frame 01 (model) | https://polyhaven.com/a/standing_picture_frame_01 | CC0 | FBX + 1k maps, mask packed | Photo frame on the dresser (07); its picture is replaced by our own |
| (lighting of the photo in the frame, `Assets/Game/Jack/Art/Props/Textures/Photo_Porch.jpg`) | Veranda (HDRI, tonemapped JPG) | https://polyhaven.com/a/veranda | CC0 | Used as the sky light when rendering the photo (the couple are our own CC0 MPFB characters, rendered in Blender with `Assets/Game/Jack/Art/Props/Source~/render_porch_photo.py`) | Photo on the dresser (07) |
| (newspaper photo, `Assets/Game/Jack/Art/Props/Textures/Newspaper.jpg`) | Garden Nook (HDRI, tonemapped JPG) | https://polyhaven.com/a/garden_nook | CC0 | Small greyscale crop | Old newspapers (07) |

Mask format (`*_MaskMS.png`): R = metallic, G = ambient occlusion, A = smoothness (1 - roughness). Normal maps are OpenGL (Unity) style.

CC0 legal code: https://creativecommons.org/publicdomain/zero/1.0/
