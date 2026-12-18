using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Import rules for the Blender-made models in Art/Models:
    ///   Characters/NAME/NAME.fbx  -> Humanoid rig (avatar from the model), URP Lit materials, cut-out hair/lashes.
    ///   Vehicles/...              -> no rig, mesh colliders, URP Lit materials built from the T_Car_* texture set
    ///                                (MetallicSmoothness = metallic in R, 1 - roughness in A).
    /// Textures in a model's Textures folder get the right type (normal maps, linear data maps).
    /// </summary>
    public class ModelImportRules : AssetPostprocessor
    {
        private const string CharactersRoot = ProjectPaths.Root + "/Art/Models/Characters/";
        private const string VehiclesRoot = ProjectPaths.Root + "/Art/Models/Vehicles/";
        private const string LitShader = "Universal Render Pipeline/Lit";

        // Bump this when the rules change so existing models are reimported with them.
        public override uint GetVersion() => 6;

        // Run after the render pipeline's own material description preprocessor.
        public override int GetPostprocessOrder() => 100;

        private static bool IsCharacter(string path) => path.StartsWith(CharactersRoot) && !path.Contains("~/");
        private static bool IsVehicle(string path) => path.StartsWith(VehiclesRoot) && !path.Contains("~/");

        private void OnPreprocessModel()
        {
            var importer = (ModelImporter)assetImporter;
            if (IsCharacter(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.importBlendShapes = true; // face shape keys (MouthOpen, MouthWide, MouthPucker, MouthSmile) from Source~/build_characters.py
                importer.isReadable = true; // only the fallback in CharacterLipSync (model without a mouth shape key) needs this
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.materialSearch = ModelImporterMaterialSearch.Local;
            }
            else if (IsVehicle(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.addCollider = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.materialSearch = ModelImporterMaterialSearch.Local;
            }
        }

        private void OnPreprocessTexture()
        {
            if (!IsCharacter(assetPath) && !IsVehicle(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (file.EndsWith("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (file.EndsWith("_roughness") || file.EndsWith("_metallic") || file.EndsWith("_ao") ||
                     file.EndsWith("_metallicsmoothness"))
            {
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            importer.maxTextureSize = IsVehicle(assetPath) ? 2048 : 2048;
        }

        /// <summary>
        /// Character textures: find each texture the FBX names in the model's own Textures folder and assign it
        /// (the default lookup does not always resolve Blender's paths).
        /// </summary>
        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!IsCharacter(assetPath)) return;
            EnsureLit(material);
            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/') + "/Textures/";
            var names = new List<string>();
            description.GetTexturePropertyNames(names);
            foreach (var prop in names)
            {
                if (!description.TryGetProperty(prop, out TexturePropertyDescription tp)) continue;
                string file = (tp.relativePath ?? tp.path ?? "").Replace('\\', '/');
                file = Path.GetFileName(file);
                if (string.IsNullOrEmpty(file)) continue;
                var tex = Tex(dir + file);
                if (tex == null) continue;
                string p = prop.ToLowerInvariant();
                if (p.Contains("normal") || p.Contains("bump"))
                {
                    material.SetTexture("_BumpMap", tex);
                    material.EnableKeyword("_NORMALMAP");
                }
                else if (p.Contains("diffuse") || p.Contains("basecolor") || p.Contains("base_color"))
                {
                    material.SetTexture("_BaseMap", tex);
                    material.SetColor("_BaseColor", Color.white);
                }
            }
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (IsVehicle(assetPath)) SetupVehicleMaterial(material);
            else if (IsCharacter(assetPath)) SetupCharacterMaterial(material);
        }

        // ------------------------------------------------------------------ vehicles

        private void SetupVehicleMaterial(Material m)
        {
            EnsureLit(m);
            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/') + "/Textures/";
            string stem = dir + "T_Car_" + m.name;
            var baseMap = Tex(stem + "_BaseColor.png");
            if (baseMap != null)
            {
                m.SetTexture("_BaseMap", baseMap);
                m.SetColor("_BaseColor", Color.white);
            }
            var normal = Tex(stem + "_Normal.png");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            var ms = Tex(stem + "_MetallicSmoothness.png");
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            var emission = Tex(stem + "_Emission.png");
            if (emission != null)
            {
                m.SetTexture("_EmissionMap", emission);
                m.SetColor("_EmissionColor", Color.white * 0.6f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (m.name == "Glass")
            {
                MakeTransparent(m);
                m.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.66f, 0.18f));
            }
        }

        // ------------------------------------------------------------------ characters

        private void SetupCharacterMaterial(Material m)
        {
            EnsureLit(m);
            var baseMap = m.GetTexture("_BaseMap");
            string texPath = baseMap != null ? AssetDatabase.GetAssetPath(baseMap) : null;
            string key = ((texPath ?? "") + " " + m.name).ToLowerInvariant();

            // Hair, brows and lashes are cards with alpha: cut them out instead of sorting them.
            bool cutout = key.Contains("eyebrow") || key.Contains("eyelash") || key.Contains("hair") ||
                          key.Contains("long01") || key.Contains("short0") || key.Contains("bob0") ||
                          key.Contains("ponytail") || key.Contains("afro") || key.Contains("braid");
            if (cutout)
            {
                MakeOpaque(m);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                MakeOpaque(m);
            }

            float smooth = 0.18f;                                   // cloth
            if (key.Contains("skin") || key.Contains("_body") || key.Contains("diffuse") && key.Contains("male")) smooth = 0.35f;
            if (key.Contains("eye") && !key.Contains("eyebrow") && !key.Contains("eyelash")) smooth = 0.85f;
            if (key.Contains("shoes")) smooth = 0.3f;
            if (cutout) smooth = 0.25f;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_BaseColor"))
            {
                var c = m.GetColor("_BaseColor");
                m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 1f));
            }
        }

        // ------------------------------------------------------------------ helpers

        private Texture2D Tex(string path)
        {
            if (!File.Exists(path)) return null;
            context?.DependsOnArtifact(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureLit(Material m)
        {
            if (m.shader != null && m.shader.name == LitShader) return;
            var lit = Shader.Find(LitShader);
            if (lit == null) return;
            var baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            var color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            m.shader = lit;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", color);
        }

        private static void MakeOpaque(Material m)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)RenderQueue.Geometry;
        }

        private static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
