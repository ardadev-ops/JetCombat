using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Import settings of the baked simulations. They hold numbers, not colours.</summary>
    internal sealed class SimulationImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/ExplosionTest/Textures/")) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (!name.StartsWith("Sim_"))
            {
                if (name.EndsWith("_Normal")) importer.textureType = TextureImporterType.NormalMap;
                importer.anisoLevel = 8;
                return;
            }
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/ExplosionTest/Trees/")) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            // The normals of the leaves point outwards on purpose, so the crown is lit softly.
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
        }
    }
}
