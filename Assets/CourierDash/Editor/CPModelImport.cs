using UnityEditor;
using UnityEngine;

namespace CourierDash.City.Editor
{
    /// <summary>
    /// Import settings for the Quaternius FBX files in Assets/CourierDash/Models.
    /// Characters: Generic rig with animations; Idle/Walk/Run loop. Everything else: static mesh, no animation.
    /// </summary>
    public sealed class CPModelImport : AssetPostprocessor
    {
        const string Root = "Assets/CourierDash/Models/";

        static bool Ours(string path) { return path.Replace('\\', '/').StartsWith(Root); }
        static bool Character(string path) { return path.Replace('\\', '/').Contains("/Characters/"); }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            m.importCameras = false;
            m.importLights = false;
            m.importVisibility = false;
            m.bakeAxisConversion = true;
            m.addCollider = false;
            m.isReadable = true; // the builder reads vertices to find the front of cars and characters
            bool character = Character(assetPath);
            m.importAnimation = character;
            m.animationType = character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (character)
            {
                m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; // without an avatar Unity adds no Animator
                m.optimizeGameObjects = false; // the courier bag is attached to the Torso bone
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/CourierDash/Textures/")) return;
            TextureImporter t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.textureShape = TextureImporterShape.Texture2D;
            t.anisoLevel = 8;
            t.wrapMode = assetPath.Contains("mountain") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
        }

        void OnPreprocessAnimation()
        {
            if (!Ours(assetPath) || !Character(assetPath)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = m.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (ModelImporterClipAnimation c in clips)
            {
                string n = c.name;
                bool loop = n.EndsWith("_Idle") || n.EndsWith("_Walk") || n.EndsWith("_Run");
                c.loopTime = loop;
                c.loopPose = false;
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }
            m.clipAnimations = clips;
        }
    }
}
