using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Tears a mesh into a left and a right half along a ragged line.</summary>
    public static class WreckMesh
    {
        public static Mesh Half(Mesh source, bool right)
        {
            Mesh half = Object.Instantiate(source);
            half.name = source.name + (right ? "_WreckRight" : "_WreckLeft");
            Vector3[] vertices = source.vertices;
            List<int> kept = new List<int>();
            for (int part = 0; part < source.subMeshCount; part++)
            {
                int[] triangles = source.GetTriangles(part);
                kept.Clear();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 centre = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                    float tear = 1.1f + Mathf.Sin(centre.z * 2.3f) * 0.5f;
                    if (centre.x > tear != right) continue;
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
                half.SetTriangles(kept, part);
            }
            return half;
        }
    }
}
