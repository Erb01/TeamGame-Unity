using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CourierDash.City.Editor
{
    /// <summary>
    /// When a .unitypackage is imported, Unity imports the FBX and PNG files before it compiles CPModelImport,
    /// so the first import uses default settings (no avatar, cubemap textures). This checks the settings after
    /// every script reload and re-imports the files whose settings are wrong; CPModelImport then fixes them.
    /// </summary>
    [InitializeOnLoad]
    public static class CPImportFixer
    {
        static CPImportFixer() { EditorApplication.delayCall += () => FixNow(false); }

        [MenuItem("Tools/Courier Dash/Fix Model and Texture Import")]
        public static void FixMenu() { int n = FixNow(true); Debug.Log("Courier Dash: re-imported " + n + " assets."); }

        /// <summary>Returns the number of re-imported assets.</summary>
        public static int FixNow(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return 0;
            List<string> wrong = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/CourierDash/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter m = AssetImporter.GetAtPath(path) as ModelImporter;
                if (m == null) continue;
                bool character = path.Replace('\\', '/').Contains("/Characters/");
                bool ok = m.isReadable && m.bakeAxisConversion &&
                          (character ? m.animationType == ModelImporterAnimationType.Generic && m.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel
                                     : m.animationType == ModelImporterAnimationType.None);
                if (character && ok)
                {
                    bool looping = false;
                    foreach (ModelImporterClipAnimation c in m.clipAnimations) if (c.name.EndsWith("_Run") && c.loopTime) looping = true;
                    ok = looping;
                }
                if (force || !ok) wrong.Add(path);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { "Assets/CourierDash/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
                if (t != null && (force || t.textureShape != TextureImporterShape.Texture2D)) wrong.Add(path);
            }
            if (wrong.Count == 0) return 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string path in wrong) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("Courier Dash: fixed import settings of " + wrong.Count + " models/textures.");
            return wrong.Count;
        }
    }
}
