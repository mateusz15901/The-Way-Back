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
| `Surfaces/decrepit_wallpaper` | Decrepit Wallpaper | https://polyhaven.com/a/decrepit_wallpaper | CC0 | Mask packed, 1k | Wallpaper in the lounge, dining room and bedrooms (07) |
| `Surfaces/dirty_concrete` | Dirty Concrete | https://polyhaven.com/a/dirty_concrete | CC0 | Mask packed, 1k | Cellar partition and ceiling (07) |
| `Surfaces/concrete_block_wall` | Concrete Block Wall | https://polyhaven.com/a/concrete_block_wall | CC0 | Mask packed, 1k | Cellar walls (07) |
| `Surfaces/old_wood_floor` | Old Wood Floor | https://polyhaven.com/a/old_wood_floor | CC0 | Mask packed, 1k | House floors (07) |
| `Surfaces/dirty_carpet` | Dirty Carpet | https://polyhaven.com/a/dirty_carpet | CC0 | Mask packed, 1k | Rugs and carpet (07) |
| `Surfaces/old_linoleum_flooring_01` | Old Linoleum Flooring 01 | https://polyhaven.com/a/old_linoleum_flooring_01 | CC0 | Mask packed, 1k | Kitchen and utility floor (07) |
| `Surfaces/ceiling_interior` | Ceiling Interior | https://polyhaven.com/a/ceiling_interior | CC0 | Mask packed, 1k | Ceilings (07) |
| `Surfaces/worn_cracked_plaster` | Worn Cracked Plaster | https://polyhaven.com/a/worn_cracked_plaster | CC0 | Mask packed, 1k | Kitchen and utility walls (07) |
| `Surfaces/concrete_floor_damaged_01` | Concrete Floor Damaged 01 | https://polyhaven.com/a/concrete_floor_damaged_01 | CC0 | Mask packed, 1k | Cellar floor, front track (07) |
| `Surfaces/plastered_wall_03` | Plastered Wall 03 | https://polyhaven.com/a/plastered_wall_03 | CC0 | Mask packed, 1k | Hall walls, front door paint (07) |
| `Surfaces/grey_roof_tiles` | Grey Roof Tiles | https://polyhaven.com/a/grey_roof_tiles | CC0 | Mask packed, 1k | Roof (07) |
| `Surfaces/brick_wall_005` | Brick Wall 005 | https://polyhaven.com/a/brick_wall_005 | CC0 | Mask packed, 1k | Outside walls, gable ends, chimney (07) |
| `Props/ArmChair_01` | Arm Chair 01 (model) | https://polyhaven.com/a/ArmChair_01 | CC0 | FBX + 1k maps, mask packed | Lounge (07 house rebuild) |
| `Props/Barrel_02` | Barrel 02 (model) | https://polyhaven.com/a/Barrel_02 | CC0 | FBX + 1k maps, mask packed | Cellar (07 house rebuild) |
| `Props/CoffeeTable_01` | Coffee Table 01 (model) | https://polyhaven.com/a/CoffeeTable_01 | CC0 | FBX + 1k maps, mask packed | Lounge (07 house rebuild) |
| `Props/Rockingchair_01` | Rocking Chair 01 (model) | https://polyhaven.com/a/Rockingchair_01 | CC0 | FBX + 1k maps, mask packed | Lounge (07 house rebuild) |
| `Props/Sofa_01` | Sofa 01 (model) | https://polyhaven.com/a/Sofa_01 | CC0 | FBX + 1k maps, mask packed | Lounge (07 house rebuild) |
| `Props/ceramic_vase_01` | Ceramic Vase 01 (model) | https://polyhaven.com/a/ceramic_vase_01 | CC0 | FBX + 1k maps, mask packed | Lounge (07 house rebuild) |
| `Props/cross_pein_hammer` | Cross Pein Hammer (model) | https://polyhaven.com/a/cross_pein_hammer | CC0 | FBX + 1k maps, mask packed | The hammer Jack finds in the drawer (07) (07 house rebuild) |
| `Props/flathead_screwdriver` | Flathead Screwdriver (model) | https://polyhaven.com/a/flathead_screwdriver | CC0 | FBX + 1k maps, mask packed | Cellar tool (07) (07 house rebuild) |
| `Props/pliers` | Pliers (model) | https://polyhaven.com/a/pliers | CC0 | FBX + 1k maps, mask packed | Workbench (07) (07 house rebuild) |
| `Props/metal_toolbox` | Metal Toolbox (model) | https://polyhaven.com/a/metal_toolbox | CC0 | FBX + 1k maps, mask packed | Workbench (07) (07 house rebuild) |
| `Props/small_oil_can_01` | Small Oil Can 01 (model) | https://polyhaven.com/a/small_oil_can_01 | CC0 | FBX + 1k maps, mask packed | Workbench (07) (07 house rebuild) |
| `Props/tool_cart` | Tool Cart (model) | https://polyhaven.com/a/tool_cart | CC0 | FBX + 1k maps, mask packed | Cellar (07) (07 house rebuild) |
| `Props/dining_chair_02` | Dining Chair 02 (model) | https://polyhaven.com/a/dining_chair_02 | CC0 | FBX + 1k maps, mask packed | Dining room, kitchen (07 house rebuild) |
| `Props/dining_table` | Dining Table (model) | https://polyhaven.com/a/dining_table | CC0 | FBX + 1k maps, mask packed | Dining room (07 house rebuild) |
| `Props/electric_stove` | Electric Stove (model) | https://polyhaven.com/a/electric_stove | CC0 | FBX + 1k maps, mask packed | Kitchen (07 house rebuild) |
| `Props/hanging_picture_frame_01` | Hanging Picture Frame 01 (model) | https://polyhaven.com/a/hanging_picture_frame_01 | CC0 | FBX + 1k maps, mask packed | Walls (07 house rebuild) |
| `Props/hanging_picture_frame_02` | Hanging Picture Frame 02 (model) | https://polyhaven.com/a/hanging_picture_frame_02 | CC0 | FBX + 1k maps, mask packed | Walls (07 house rebuild) |
| `Props/mantel_clock_01` | Mantel Clock 01 (model) | https://polyhaven.com/a/mantel_clock_01 | CC0 | FBX + 1k maps, mask packed | Bedroom, lounge (07 house rebuild) |
| `Props/alarm_clock_01` | Alarm Clock 01 (model) | https://polyhaven.com/a/alarm_clock_01 | CC0 | FBX + 1k maps, mask packed | Bedside (07 house rebuild) |
| `Props/metal_jerrycan` | Metal Jerrycan (model) | https://polyhaven.com/a/metal_jerrycan | CC0 | FBX + 1k maps, mask packed | Utility room (07 house rebuild) |
| `Props/old_bed_frame` | Old Bed Frame (model) | https://polyhaven.com/a/old_bed_frame | CC0 | FBX + 1k maps, mask packed | Master bedroom, cellar (07 house rebuild) |
| `Props/ornate_mirror_01` | Ornate Mirror 01 (model) | https://polyhaven.com/a/ornate_mirror_01 | CC0 | FBX + 1k maps, mask packed | Hall, bedroom (07 house rebuild) |
| `Props/painted_wooden_cabinet` | Painted Wooden Cabinet (model) | https://polyhaven.com/a/painted_wooden_cabinet | CC0 | FBX + 1k maps, mask packed | Kitchen, dining room (07 house rebuild) |
| `Props/painted_wooden_chair_01` | Painted Wooden Chair 01 (model) | https://polyhaven.com/a/painted_wooden_chair_01 | CC0 | FBX + 1k maps, mask packed | Study, kitchen (07 house rebuild) |
| `Props/painted_wooden_nightstand` | Painted Wooden Nightstand (model) | https://polyhaven.com/a/painted_wooden_nightstand | CC0 | FBX + 1k maps, mask packed | Bedroom (07 house rebuild) |
| `Props/painted_wooden_shelves` | Painted Wooden Shelves (model) | https://polyhaven.com/a/painted_wooden_shelves | CC0 | FBX + 1k maps, mask packed | Study, utility (07 house rebuild) |
| `Props/pot_enamel_01` | Pot Enamel 01 (model) | https://polyhaven.com/a/pot_enamel_01 | CC0 | FBX + 1k maps, mask packed | Kitchen (07 house rebuild) |
| `Props/power_box_01` | Power Box 01 (model) | https://polyhaven.com/a/power_box_01 | CC0 | FBX + 1k maps, mask packed | Utility room fuse box (07 house rebuild) |
| `Props/round_wooden_table_01` | Round Wooden Table 01 (model) | https://polyhaven.com/a/round_wooden_table_01 | CC0 | FBX + 1k maps, mask packed | Kitchen (07 house rebuild) |
| `Props/russian_food_cans_01` | Russian Food Cans 01 (model) | https://polyhaven.com/a/russian_food_cans_01 | CC0 | FBX + 1k maps, mask packed | Cellar tins (07 house rebuild) |
| `Props/side_table_01` | Side Table 01 (model) | https://polyhaven.com/a/side_table_01 | CC0 | FBX + 1k maps, mask packed | Hall (07 house rebuild) |
| `Props/steel_frame_shelves_01` | Steel Frame Shelves 01 (model) | https://polyhaven.com/a/steel_frame_shelves_01 | CC0 | FBX + 1k maps, mask packed | Cellar (07 house rebuild) |
| `Props/throw_pillows_01` | Throw Pillows 01 (model) | https://polyhaven.com/a/throw_pillows_01 | CC0 | FBX + 1k maps, mask packed | Sofa (07 house rebuild) |
| `Props/vintage_electric_kettle` | Vintage Electric Kettle (model) | https://polyhaven.com/a/vintage_electric_kettle | CC0 | FBX + 1k maps, mask packed | Kitchen (07 house rebuild) |
| `Props/vintage_grandfather_clock_01` | Vintage Grandfather Clock 01 (model) | https://polyhaven.com/a/vintage_grandfather_clock_01 | CC0 | FBX + 1k maps, mask packed | Hall (07 house rebuild) |
| `Props/vintage_oil_lamp` | Vintage Oil Lamp (model) | https://polyhaven.com/a/vintage_oil_lamp | CC0 | FBX + 1k maps, mask packed | Shelves (07 house rebuild) |
| `Props/vintage_radio_transceiver` | Vintage Radio Transceiver (model) | https://polyhaven.com/a/vintage_radio_transceiver | CC0 | FBX + 1k maps, mask packed | Study (07 house rebuild) |
| `Props/wall_clock` | Wall Clock (model) | https://polyhaven.com/a/wall_clock | CC0 | FBX + 1k maps, mask packed | Rooms (07 house rebuild) |
| `Props/wicker_basket_01` | Wicker Basket 01 (model) | https://polyhaven.com/a/wicker_basket_01 | CC0 | FBX + 1k maps, mask packed | Kitchen (07 house rebuild) |
| `Props/wooden_bookshelf_worn` | Wooden Bookshelf Worn (model) | https://polyhaven.com/a/wooden_bookshelf_worn | CC0 | FBX + 1k maps, mask packed | Lounge, study (07 house rebuild) |
| `Props/wooden_crate_01` | Wooden Crate 01 (model) | https://polyhaven.com/a/wooden_crate_01 | CC0 | FBX + 1k maps, mask packed | Cellar (07 house rebuild) |
| `Props/wooden_crate_02` | Wooden Crate 02 (model) | https://polyhaven.com/a/wooden_crate_02 | CC0 | FBX + 1k maps, mask packed | Cellar (07 house rebuild) |
| `Props/wooden_stool_01` | Wooden Stool 01 (model) | https://polyhaven.com/a/wooden_stool_01 | CC0 | FBX + 1k maps, mask packed | Kitchen, cellar (07 house rebuild) |
| `Props/wooden_table_02` | Wooden Table 02 (model) | https://polyhaven.com/a/wooden_table_02 | CC0 | FBX + 1k maps, mask packed | Study (07 house rebuild) |
| `Surfaces/forest_floor` | Forest Floor | https://polyhaven.com/a/forest_floor | CC0 | Mask packed, 1k | Terrain (07 forest) |
| `Surfaces/forrest_ground_01` | Forrest Ground 01 | https://polyhaven.com/a/forrest_ground_01 | CC0 | Mask packed, 1k | Terrain (07 forest) |
| `Props/fern_02` | Fern 02 (model) | https://polyhaven.com/a/fern_02 | CC0 | Decimated; alpha merged into BaseColor; mask packed | Ferns (07 forest) |
| `Props/dry_branches_medium_01` | Dry Branches Medium 01 (model) | https://polyhaven.com/a/dry_branches_medium_01 | CC0 | Decimated; mask packed | Fallen branches (07 forest) |
| `Props/tree_stump_01` | Tree Stump 01 (model) | https://polyhaven.com/a/tree_stump_01 | CC0 | Decimated to about 7k tris; mask packed | Stumps (07 forest) |
| `Props/dead_tree_trunk` | Dead Tree Trunk (model) | https://polyhaven.com/a/dead_tree_trunk | CC0 | Decimated to about 9k tris; mask packed | Fallen logs (07 forest) |
| `Props/rock_moss_set_01` | Rock Moss Set 01 (model) | https://polyhaven.com/a/rock_moss_set_01 | CC0 | Decimated to about 12k tris; mask packed | Rocks (07 forest) |
| `Props/rock_07` | Rock 07 (model) | https://polyhaven.com/a/rock_07 | CC0 | Decimated to about 5k tris; mask packed | Rocks (07 forest) |
| `Props/boulder_01` | Boulder 01 (model) | https://polyhaven.com/a/boulder_01 | CC0 | Decimated to about 9k tris; mask packed | Boulders (07 forest) |
| `Assets/Game/Jack/Art/Forest/` | Fir Tree 01 (twig + bark textures), Grass Medium 01 (texture) | https://polyhaven.com/a/fir_tree_01, https://polyhaven.com/a/grass_medium_01 | CC0 | Our own spruce/sapling/dead-tree models (Blender, `Source~/build_forest.py`) using a branch card composited from the twig atlas, and a grass tuft cut out | Trees and grass (07 forest) |
| `Assets/Game/Jack/Art/Forest/` (undergrowth) | Shrub 02, Shrub 04, Nettle Plant, Grass Medium 02, Weed Plant 02 (models + textures) | https://polyhaven.com/a/shrub_02, https://polyhaven.com/a/shrub_04, https://polyhaven.com/a/nettle_plant, https://polyhaven.com/a/grass_medium_02, https://polyhaven.com/a/weed_plant_02 | CC0 | Single plants scattered into clumps and decimated in Blender (`Source~/build_undergrowth.py`), 1k maps, alpha merged into BaseColor | Bushes, grass, nettles, weeds (07 forest) |
| `Assets/Game/Jack/Art/Forest/Sky/` | Kloppenheim 02 Pure Sky (HDRI) | https://polyhaven.com/a/kloppenheim_02_puresky | CC0 | 2k, moon clamped to 30 so it doesn't flood the bloom | Night sky (07) |
| `Assets/Game/Jack/Art/House/` | (our own models: key, door, workbench, lamps, window, units, radiator, notebook, chest of drawers) | n/a | ours (Blender, sources in `Source~`) | n/a | The 07 house |
| `Jack/Resources/TheWayOut/Arms/book_leather.jpg` | Brown Leather (texture, by Rob Tuytel) | https://polyhaven.com/a/brown_leather | CC0 | 1k albedo, tinted | Survival book cover (N) |

Mask format (`*_MaskMS.png`): R = metallic, G = ambient occlusion, A = smoothness (1 - roughness). Normal maps are OpenGL (Unity) style.

CC0 legal code: https://creativecommons.org/publicdomain/zero/1.0/


## Used by the blanket inventory (Space) and the rucksack, converted by `Assets/Game/Jack/Art/Backpack/Source~/build_realistic_items.py`

All **Poly Haven, CC0 1.0**. Models: [Stone 01](https://polyhaven.com/a/stone_01), [Long Life Food](https://polyhaven.com/a/long_life_food), [Hatchet](https://polyhaven.com/a/hatchet),
[Fish Knife](https://polyhaven.com/a/fish_knife), [Small Plastic Torch](https://polyhaven.com/a/small_plastic_torch), [Medical Tape](https://polyhaven.com/a/medical_tape).
Textures: [Bark Brown 02](https://polyhaven.com/a/bark_brown_02), [Hessian 230](https://polyhaven.com/a/hessian_230), [Hessian 380](https://polyhaven.com/a/hessian_380),
[Forrest Ground 01](https://polyhaven.com/a/forrest_ground_01). Changes: models re-oriented and re-scaled to our item convention (long axis up, origin on the base), textures
resized to 1024 px and repacked (BaseColor / Normal / MaskMS) in `Assets/Game/Jack/Resources/TheWayOut/Backpack/Tex`.

The camo blanket texture (`Assets/Game/Jack/Resources/TheWayOut/Blanket/camo_albedo.png`) is cut from the product photo of a multicam quilted blanket that the project owner supplied as the reference and allowed us to use.

## Sketchfab (CC-BY 4.0)

| Model | Author | Link | Licence | What we changed | Used for |
|---|---|---|---|---|---|
| Simple european Compact van (`Assets/Game/Jack/Art/House/Source~/CompactVan_MaG80/YeoangV.fbx`) | MaG80 | https://sketchfab.com/3d-models/simple-european-compact-van-794dd0d59d7d4eae9a15a87802546619 | CC Attribution 4.0 | Rescaled to 4.1 m, four doors cut out with hinge pivots, rear window closed, lining, seats and cargo area added, stock-photo grille texture (it carried a stock-agency watermark) replaced by a flat material; build script `build_van_mag.py` | The van in the car visit (07) |
| `Surfaces/grass_ground` | Grass Ground | https://polyhaven.com/a/grass_ground | CC0 | 2k, mask packed | Lawn / verge ground (01, 02) |
| `Surfaces/terlenka` | Terlenka | https://polyhaven.com/a/terlenka | CC0 | 1k, desaturated to neutral grey so the material tint sets the colour, mask packed | Police uniforms |
| `Surfaces/stretch_poplin` | Stretch Poplin | https://polyhaven.com/a/stretch_poplin | CC0 | 1k, desaturated to neutral grey, mask packed | Medical and paramedic uniforms |
| `Surfaces/rough_linen` | Rough Linen | https://polyhaven.com/a/rough_linen | CC0 | 1k, desaturated to neutral grey, mask packed | Mattress ticking |

**Resolution upgrade (2026-12-20):** beige_wall_001, brown_planks_04, dark_wooden_planks, decrepit_wallpaper, old_wood_floor, plastered_wall_03, worn_cracked_plaster, concrete_block_wall, concrete_floor_damaged_01, dirty_concrete, brick_wall_005, dirty_carpet and old_linoleum_flooring_01 were 1k and are now the 2k originals from the same Poly Haven assets (same names, same packing, same UVs, so no material or lightmap changes).

## AmbientCG (CC0)

Files under `ThirdParty/AmbientCG/` come from **AmbientCG** (https://ambientcg.com) and are **CC0 1.0** (public domain, no
attribution needed, so they are not in the in-game credits). Same layout and packing as the Poly Haven sets
(NAME_BaseColor / NAME_Normal (OpenGL) / NAME_MaskMS: R metalness, G occlusion, A smoothness = 1 - roughness), 2k.

| Folder | AmbientCG asset | Link | Licence | What we changed | Used for |
|---|---|---|---|---|---|
| `Surfaces/metal_063` | Metal063 | https://ambientcg.com/view?id=Metal063 | CC0 | Mask packed, 2k | `M_Metal` (frames, trolley, IV stand, fixtures) |
| `Surfaces/plastic_006` | Plastic006 | https://ambientcg.com/view?id=Plastic006 | CC0 | Mask packed, 2k | `M_Plastic` (casings, handsets, keyboards) |
| `Surfaces/paper_001` | Paper001 | https://ambientcg.com/view?id=Paper001 | CC0 | Mask packed, 2k | `M_Paper` (notepads, papers, signs, white trim) |
| `Surfaces/tiles_107` | Tiles107 | https://ambientcg.com/view?id=Tiles107 | CC0 | Mask packed (AO from the set), 2k | `M_FloorTiles` (hospital and police room floors; replaces the brown terracotta `floor_tiles_08`, which stays in the folder, unused) |

## Height maps

`NAME_Height.png` next to a set is that set's own displacement map (grey, white = high; Poly Haven or AmbientCG, both CC0, converted to 8-bit
grey), used for parallax relief in URP Lit. Depths are listed in `ThirdPartyArt.HeightScale`.
