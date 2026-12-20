using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Import settings for Jack's Mixamo body animations (<c>Assets/Game/Jack/Resources/TheWayOut/Animations</c>): Humanoid rig that
    /// reuses the avatar of Jack's own model (the files carry Jack's skeleton, retargeted by Mixamo), every clip loops, root motion is
    /// baked into the pose so the clips stay in place (the player controller moves the body, not the animation), and no materials are
    /// imported (the meshes in the files are never used; Jack's own materials stay on his own model).
    /// </summary>
    public class JackAnimationImportRules : AssetPostprocessor
    {
        private const string Root = "Assets/Game/Jack/Resources/TheWayOut/Animations/";
        private const string JackModel = "Assets/_Project/Art/Models/Characters/Jack/Jack.fbx";

        // Bump when the rules change so the files are reimported with them.
        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;

            var avatar = AssetDatabase.LoadAllAssetsAtPath(JackModel).OfType<Avatar>().FirstOrDefault();
            if (avatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
            }
            else
            {
                Debug.LogWarning("[JackAnimationImportRules] Jack.fbx has no avatar yet; importing from the animation file itself. Reimport " + assetPath + " after Jack.fbx.");
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }

            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            // Mixamo files hold one take; keep that one, named after the file so code can find it by name.
            var clip = clips[0];
            clip.name = name;
            clip.loopTime = true;
            clip.loopPose = true;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { clip };
        }
    }
}
