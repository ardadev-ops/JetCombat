using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Gives ground, houses, streets and trees the shaders that show damage. The maps and values of
    /// the materials stay, because the property names are those of URP Lit.
    /// </summary>
    internal static class DamageSetup
    {
        private const string Lit = "Universal Render Pipeline/Lit";

        public static void MakeDamageable(params Material[] materials)
        {
            foreach (Material material in materials)
            {
                // Water and trees have shaders of their own.
                if (material != null && material.shader != null && material.shader.name == Lit) Use(material, "JetWars/City");
            }
        }

        public static void MakeTrees(Material foliage)
        {
            Use(foliage, "JetWars/Foliage");
            foliage.renderQueue = -1;
        }

        private static void Use(Material material, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[JetWars] Shader not found: " + shaderName);
                return;
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }
    }
}
