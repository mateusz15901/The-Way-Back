using UnityEditor;
using UnityEngine;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Import settings for the third-party texture sets used by <see cref="ThirdPartyArt"/>:
    /// NAME_Normal = normal map, NAME_MaskMS = linear data (metallic / AO / smoothness),
    /// foliage colour maps keep their alpha coverage in the mips so distant branches don't thin out.
    /// </summary>
    public class ThirdPartyTextureImportRules : AssetPostprocessor
    {
        // Bump when the rules change so the textures are reimported with them.
        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ThirdPartyArt.Root + "/") && !assetPath.StartsWith(ThirdPartyArt.AmbientRoot + "/")) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool foliage = assetPath.Contains("/Foliage/");

            importer.mipmapEnabled = true;
            importer.anisoLevel = foliage ? 1 : 8;     // ground and walls are seen at grazing angles
            importer.wrapMode = foliage ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            if (file.EndsWith("_Normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (file.EndsWith("_Height"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;   // height is data, not colour
            }
            else if (file.EndsWith("_MaskMS"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                if (foliage)
                {
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.alphaIsTransparency = true;
                    importer.mipMapsPreserveCoverage = true;
                    importer.alphaTestReferenceValue = 0.4f;
                }
            }
        }
    }
}
