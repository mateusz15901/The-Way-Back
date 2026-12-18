using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// The undergrowth between the trees: leafy and dry bushes, nettle patches, weeds and, above all, hundreds of real 3D
    /// grass clumps (Poly Haven CC0 scans clumped together by Art/Forest/Source~/build_undergrowth.py, two LODs each) so the
    /// ground reads as thick low plants and not as a flat texture. Seeded, so every rebuild is the same. Grass is thicker
    /// around the clearing and thins with distance; every clump is culled by its LOD group, so weak PCs only pay for what is near.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        private sealed class PlantFamily
        {
            public string Source;       // Poly Haven asset the textures came from (Plant_<Source>_BaseColor)
            public Color Tint;
            public float Cutoff;
            public string[] Models;
            public Material Material;
        }

        private static PlantFamily Family(string source, Color tint, float cutoff, params string[] models)
        {
            var f = new PlantFamily { Source = source, Tint = tint, Cutoff = cutoff, Models = models };
            var m = Lit($"M_Forest_Plant_{source}", LoadTexture($"{ForestRoot}/Textures/Plant_{source}_BaseColor"), tint, 0.12f,
                LoadTexture($"{ForestRoot}/Textures/Plant_{source}_Normal"));
            Cutout(m, cutoff);
            m.SetFloat("_Cull", 0f);          // leaves are seen from both sides
            m.doubleSidedGI = true;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            f.Material = m;
            return f;
        }

        private static void PlaceUndergrowth(Transform parent, System.Random rng)
        {
            var root = Group(parent, "Undergrowth").transform;
            float R() => (float)rng.NextDouble();
            Vector2 c = _houseRect.center;

            var leafy = Family("shrub_04", new Color(0.55f, 0.62f, 0.5f), 0.45f, "Bush_Leafy_A", "Bush_Leafy_B", "Bush_Leafy_C");
            var dry = Family("shrub_02", new Color(0.55f, 0.52f, 0.46f), 0.45f, "Bush_Dry_A", "Bush_Dry_B");
            var nettle = Family("nettle_plant", new Color(0.5f, 0.6f, 0.46f), 0.45f, "Nettles_A", "Nettles_B");
            var grass = Family("grass_medium_02", new Color(0.62f, 0.7f, 0.5f), 0.4f, "Grass_A", "Grass_B", "Grass_C");
            var weeds = Family("weed_plant_02", new Color(0.5f, 0.6f, 0.46f), 0.45f, "Weeds_A");

            // family, count, min/max radius from the house centre, scale range, house clearance, track clearance, patchiness (0 = even)
            Scatter(root, leafy, 170, 5f, 48f, 0.9f, 1.5f, 3.5f, 1.2f, 0.4f);
            Scatter(root, dry, 70, 6f, 50f, 0.9f, 1.6f, 4f, 1.2f, 0.4f);
            Scatter(root, nettle, 110, 4f, 40f, 0.9f, 1.5f, 3f, 1.0f, 0.7f);
            Scatter(root, weeds, 130, 3.5f, 35f, 0.9f, 1.4f, 3f, 0.9f, 0.6f);
            Scatter(root, grass, 1100, 2.6f, 34f, 0.85f, 1.45f, 2.6f, 0.7f, 0.55f);

            void Scatter(Transform parentT, PlantFamily fam, int n, float minR, float maxR, float minS, float maxS, float houseClear, float trackClear, float patch)
            {
                var group = Group(parentT, fam.Source).transform;
                int placed = 0, guard = 0;
                float seed = 11f + fam.Source.Length * 3.7f;
                while (placed < n && guard++ < n * 30)
                {
                    float a = R() * Mathf.PI * 2f, r = Mathf.Lerp(minR, maxR, Mathf.Sqrt(R()));
                    var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (!Clear(p.x, p.y, houseClear, trackClear)) continue;
                    if (Noise(p.x, p.y, 6f, seed) < Mathf.Lerp(-1f, 0.15f, patch) - 0.0f && R() < patch) continue;   // clustered into patches
                    string model = fam.Models[rng.Next(fam.Models.Length)];
                    var go = Plant(model, fam, group, new Vector3(p.x, Ground(p.x, p.y) - 0.03f, p.y), R() * 360f, Mathf.Lerp(minS, maxS, R()));
                    if (go == null) return;
                    placed++;
                }
            }
        }

        /// <summary>One clump from Art/Forest/Models with its two LODs, material by family, tilted slightly to the ground.</summary>
        private static GameObject Plant(string model, PlantFamily fam, Transform parent, Vector3 at, float yaw, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestRoot}/Models/{model}.fbx");
            if (asset == null) { ModelsMissing++; Debug.LogWarning($"[JackHouse] Can't load {ForestRoot}/Models/{model}.fbx"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            Vector3 n = _terrain != null
                ? _terrain.terrainData.GetInterpolatedNormal((at.x - _terrain.transform.position.x) / TerrainSize, (at.z - _terrain.transform.position.z) / TerrainSize)
                : Vector3.up;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, 0.6f)) * Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale * scale;

            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = fam.Material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = r.name.Contains("LOD1") ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                (r.name.Contains("LOD1") ? lod1 : lod0).Add(r);
            }
            var group = go.GetComponent<LODGroup>();
            if (group == null) group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.12f, lod0.ToArray()), new LOD(0.012f, lod1.ToArray()) });
            group.RecalculateBounds();
            go.isStatic = true;
            ModelsPlaced++;
            return go;
        }
    }
}
