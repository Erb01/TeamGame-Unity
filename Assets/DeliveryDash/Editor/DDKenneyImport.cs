using UnityEditor;
using UnityEngine;

namespace DeliveryDash
{
    // Import settings for the Kenney City Kit models (Assets/ThirdParty/Kenney City Kit).
    // Meshes stay readable because the game merges many buildings into a few meshes at start.
    // Materials are not imported: the game gives the models its own shader with the Kenney palette texture.
    public sealed class DDKenneyImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/KenneyCity/")) return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.isReadable = true;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/KenneyCity/")) return;
            TextureImporter texture = (TextureImporter)assetImporter;
            texture.mipmapEnabled = false;
            texture.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
