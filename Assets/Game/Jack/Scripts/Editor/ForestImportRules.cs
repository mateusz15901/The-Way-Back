using UnityEditor;
using UnityEngine;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Import settings for scene 07's forest art (<c>Assets/Game/Jack/Art/Forest</c>): NAME_Normal textures are normal maps,
    /// the branch and grass cards keep their alpha coverage in the mips (so far trees don't thin out to sticks), and the
    /// tree models keep their own normals (the branch cards carry canopy normals so they shade like a crown, not like flat
    /// planes); the builder swaps their imported materials for its own by slot name.
    /// </summary>
    public class ForestImportRules : AssetPostprocessor
    {
        private const string Root = "Assets/Game/Jack/Art/Forest/";

        // Bump when the rules change so the files are reimported with them.
        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root) || assetPath.Contains("~/")) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.Contains("/Sky/"))
            {
                // Night sky panorama for the skybox: HDR, no mips (they seam at the wrap), wraps round horizontally.
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                return;
            }
            bool card = file.StartsWith("FirBranch") || file.StartsWith("Grass") || (file.StartsWith("Plant_") && file.EndsWith("_BaseColor")) || file.StartsWith("Mist");

            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = card ? 1 : 4;
            importer.wrapMode = card ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;

            if (file.EndsWith("_Normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                return;
            }
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            if (card)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.45f;
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root) || assetPath.Contains("~/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
        }
    }
}
