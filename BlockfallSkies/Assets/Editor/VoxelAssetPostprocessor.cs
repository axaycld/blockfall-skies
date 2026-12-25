using UnityEditor;
using UnityEngine;

namespace BlockfallSkies.Editor
{
    /// <summary>
    /// Ensures every Blender 5.3 micro-voxel FBX in Assets/Resources/Models and every 512x512 studio PBR
    /// texture in Assets/Resources/Textures imports with exact axis conversion, linear data precision,
    /// crisp uncompressed bevels, and zero extraneous FBX material creation.
    /// </summary>
    public class VoxelAssetPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/Models/")) return;

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = false;
            importer.optimizeMeshVertices = false;
            importer.weldVertices = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Textures/")) return;

            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 512;

            if (assetPath.EndsWith("WetAsphalt_Normal.png"))
            {
                // Assigned to URP/Lit _BumpMap -> standard Unity NormalMap import
                importer.textureType = TextureImporterType.NormalMap;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.EndsWith("_Normal.png") || assetPath.EndsWith("_Mask.png"))
            {
                // Sampled directly in VoxelMicroPBR.shader (xyz * 2 - 1) -> Linear uncompressed RGB!
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.EndsWith("StormCloud_Alpha.png") || assetPath.EndsWith("GlowHalo_Alpha.png"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
