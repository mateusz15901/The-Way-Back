using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Chapter01;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Real tree models for the main menu: the road forest's positions (<see cref="ForestRoadBuilder"/> hands them back)
    /// are filled with our Blender-built spruces (photo-scanned Poly Haven CC0 bark and fir-branch textures, two LODs each)
    /// instead of the procedural card trees. Models and textures are only referenced, they stay in the Jack side's
    /// Art/Forest folder.
    /// </summary>
    internal static partial class MainMenuBuilder
    {
        private const string TreeRoot = "Assets/Game/Jack/Art/Forest";
        private const float TreeMaxDistance = 48f;      // metres either side of the road; beyond that the fog hides it anyway

        private static Material _treeBark, _treeBranch;

        private static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TreeRoot}/Textures/{name}.jpg");
            return t != null ? t : AssetDatabase.LoadAssetAtPath<Texture2D>($"{TreeRoot}/Textures/{name}.png");
        }

        private static Material TreeMaterial(string genFolder, string name, string colour, string normal, Color tint, bool cutout)
        {
            string path = $"{genFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var c = Tex(colour);
            var n = Tex(normal);
            m.SetTexture("_BaseMap", c);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            if (n != null)
            {
                m.SetTexture("_BumpMap", n);
                m.EnableKeyword("_NORMALMAP");
            }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.42f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Puts a model tree at every spot within reach of the road. Returns how many were placed.</summary>
        internal static int PlaceModelTrees(Transform parent, RoadPath road, List<(Vector3 position, Quaternion rotation, float scale, bool dead)> spots, string genFolder = null)
        {
            genFolder = genFolder ?? GenFolder;
            ProjectPaths.EnsureFolder(genFolder);
            _treeBark = TreeMaterial(genFolder, "M_MenuFirBark", "FirBark_BaseColor", "FirBark_Normal", new Color(0.62f, 0.6f, 0.58f), false);
            _treeBranch = TreeMaterial(genFolder, "M_MenuFirBranch", "FirBranch_BaseColor", "FirBranch_Normal", new Color(0.55f, 0.62f, 0.55f), true);

            string[] living = { "Spruce_A", "Spruce_B", "Spruce_C" };
            var rng = new System.Random(Seed + 31);
            int placed = 0;
            foreach (var (position, rotation, scale, dead) in spots)
            {
                string model = dead ? "DeadSpruce" : living[rng.Next(living.Length)];
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{TreeRoot}/Models/{model}.fbx");
                if (asset == null) continue;   // Git LFS not pulled: leave the gap rather than fail the build

                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = model;
                go.transform.SetParent(parent, false);
                go.transform.position = position;
                go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * asset.transform.rotation;
                go.transform.localScale = asset.transform.localScale * Mathf.Clamp(scale, 0.8f, 1.3f);

                var lod0 = new List<Renderer>();
                var lod1 = new List<Renderer>();
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = mats[i] != null && mats[i].name.ToLowerInvariant().Contains("branch") ? _treeBranch : _treeBark;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off;   // night scene with a faint moon; canopy cards would cast shards
                    (r.name.Contains("LOD1") ? lod1 : lod0).Add(r);
                }
                // Not '??': Unity's missing-component null is not a real null, so ?? would keep the dead reference.
                var group = go.GetComponent<LODGroup>();
                if (group == null) group = go.AddComponent<LODGroup>();
                if (lod0.Count == 0) { lod0.AddRange(lod1); lod1.Clear(); }   // a model without an LOD0/LOD1 split
                var lods = new List<LOD> { new LOD(lod1.Count > 0 ? 0.2f : 0.012f, lod0.ToArray()) };
                if (lod1.Count > 0) lods.Add(new LOD(0.012f, lod1.ToArray()));
                group.SetLODs(lods.ToArray());
                group.RecalculateBounds();
                placed++;
            }
            return placed;
        }
    }
}
