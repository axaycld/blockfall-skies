using UnityEditor;

namespace BlockfallSkies.Editor
{
    /// <summary>Import settings for the models built by Tools/build_models.py. Material slot names must survive import.</summary>
    public class ModelImportSettings : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/Models/")) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1f;
            m.useFileScale = true;
            m.bakeAxisConversion = false;
            m.isReadable = true;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.importBlendShapes = m.importVisibility = m.importCameras = m.importLights = m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
        }

        public override uint GetVersion() => 4;
    }
}
