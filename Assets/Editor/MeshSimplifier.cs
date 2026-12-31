using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Thin wrapper around meshoptimizer (native, editor only, see Assets/ThirdParty/meshoptimizer).
    /// Without the native library, e.g. on another operating system, meshes simply stay unsimplified.
    /// </summary>
    public static class MeshSimplifier
    {
        [DllImport("meshoptimizer")]
        private static extern UIntPtr meshopt_simplify(uint[] destination, uint[] indices, UIntPtr indexCount, Vector3[] positions,
            UIntPtr vertexCount, UIntPtr stride, UIntPtr targetIndexCount, float targetError, uint options, out float resultError);

        [DllImport("meshoptimizer")]
        private static extern void meshopt_optimizeVertexCache(uint[] destination, uint[] indices, UIntPtr indexCount, UIntPtr vertexCount);

        private const uint LockBorder = 1;

        /// <summary>
        /// Reduces triangles where the shape allows it. <paramref name="remap"/> lists the original
        /// vertex for every remaining one, so other attributes can be carried over.
        /// </summary>
        /// <param name="targetShare">Triangle share to aim for (0..1).</param>
        /// <param name="maxError">Largest allowed deviation relative to the mesh size.</param>
        public static bool TrySimplify(Vector3[] positions, int[] triangles, float targetShare, float maxError, out int[] simplified, out List<int> remap)
        {
            simplified = null;
            remap = null;
            uint[] source = new uint[triangles.Length];
            for (int i = 0; i < source.Length; i++) source[i] = (uint)triangles[i];
            uint[] result = new uint[triangles.Length];
            uint[] ordered;

            try
            {
                UIntPtr vertexCount = new UIntPtr((uint)positions.Length);
                float error;
                uint count = meshopt_simplify(result, source, new UIntPtr((uint)source.Length), positions, vertexCount, new UIntPtr(12u),
                    new UIntPtr((uint)(triangles.Length * targetShare) / 3u * 3u), maxError, LockBorder, out error).ToUInt32();
                if (count == 0) return false;
                Array.Resize(ref result, (int)count);
                ordered = new uint[count];
                meshopt_optimizeVertexCache(ordered, result, new UIntPtr(count), vertexCount);
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException)
            {
                return false;
            }

            // Drop vertices that are no longer used, in the order the triangles need them.
            remap = new List<int>();
            int[] newIndex = new int[positions.Length];
            for (int i = 0; i < newIndex.Length; i++) newIndex[i] = -1;
            simplified = new int[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                int old = (int)ordered[i];
                if (newIndex[old] < 0)
                {
                    newIndex[old] = remap.Count;
                    remap.Add(old);
                }
                simplified[i] = newIndex[old];
            }
            return true;
        }
    }
}
