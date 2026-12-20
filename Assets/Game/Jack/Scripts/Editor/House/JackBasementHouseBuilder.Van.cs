using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayOut.Jack.House;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// The unmarked panel van of the car visit (see <see cref="BuildCarVisit"/>): the CC-BY "Simple european Compact van" by MaG80 reworked in Blender
    /// (<c>Art/House/Source~/build_van_mag.py</c> → <c>Art/House/Models/PanelVan.fbx</c>), with no badge and no
    /// lettering, and the Fold's hand-painted mark on both sides.
    /// Four openable doors are separate child nodes whose origin is on the hinge line (rotate around local Y, outwards):
    /// <c>Door_Cab_XPos</c>, <c>Door_Cab_XNeg</c>, <c>Door_Rear_XPos</c>, <c>Door_Rear_XNeg</c>. Nothing animates them yet.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        /// <summary>Local position (van space, +Z is forward) of the headlights; the model's front bumper is at about z = 2.09.</summary>
        private static readonly Vector3 VanHeadlight = new Vector3(0.58f, 0.98f, 2.0f);

        /// <summary>Puts the van model under <paramref name="car"/>. Returns false (and warns) if the FBX can't be loaded, so the caller can fall back to bare lights.</summary>
        private static bool BuildVan(Transform car)
        {
            var overrides = new Dictionary<string, Material>
            {
                ["van_paint"] = Flat("VanPaint", new Color(0.62f, 0.63f, 0.62f), 0.5f, 0.15f),
                ["interior_dark"] = Flat("VanInterior", new Color(0.03f, 0.03f, 0.03f), 0.1f),
                ["trim_grey"] = Flat("VanMouldings", new Color(0.13f, 0.13f, 0.13f), 0.25f),
                ["bumper_grey"] = Flat("VanBumper", new Color(0.11f, 0.11f, 0.11f), 0.3f),
                ["van_glass"] = Flat("VanGlass", new Color(0.015f, 0.02f, 0.025f), 0.92f),
                ["trim_black"] = Flat("VanTrim", new Color(0.03f, 0.03f, 0.03f), 0.3f),
                ["tire"] = Flat("VanTire", new Color(0.02f, 0.02f, 0.02f), 0.15f),
                ["arch_dark"] = Flat("VanArch", new Color(0.015f, 0.014f, 0.012f), 0.05f),
                ["headlamp_housing"] = Flat("VanLampHousing", new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.4f),
                ["headlamp_lens"] = LensMaterial(),
                ["headlamp_cover"] = Glass(),
                ["steel"] = Flat("VanRim", new Color(0.55f, 0.55f, 0.56f), 0.6f, 0.8f),
                ["indicator"] = Flat("VanIndicator", new Color(0.8f, 0.4f, 0.05f), 0.7f),
                ["taillight"] = Glow("VanTaillight", new Color(0.32f, 0.02f, 0.02f), new Color(1.1f, 0.04f, 0.03f)),   // lit tail lamps: soft red glow
                ["plate_blank"] = Flat("VanPlate", new Color(0.8f, 0.8f, 0.74f), 0.3f),
                ["fold_mark"] = AlphaClip(Decal("VanFoldMark", "Assets/Game/Shared/Art/TheFold/TheFold_Mark_Painted", new Color(0.8f, 0.8f, 0.8f))),
            };
            var van = Own("PanelVan", car, "Van", car.position, 0f, 1f, overrides);
            if (van == null)
            {
                Debug.LogError("[JackHouse] The van model PanelVan.fbx could not be loaded, so the car visit is only two lights. If the file is a few hundred bytes of text, Git LFS has not downloaded it: run 'git lfs pull', let Unity import, then Rebuild Placeholder Prefabs and Scenes again.");
                return false;
            }
            foreach (var r in van.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("FoldMark")) r.shadowCastingMode = ShadowCastingMode.Off;
            van.AddComponent<VehicleSuspension>();   // follows the terrain: tilts and lifts the body so all four wheels sit on the ground
            van.AddComponent<VehicleWheels>();   // wheels spin with the movement and the front ones turn a little in bends
            Debug.Log($"[JackHouse] Van placed with {van.GetComponentsInChildren<Renderer>(true).Length} parts.");
            return true;
        }
    }
}
