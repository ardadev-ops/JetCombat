using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Tears a mesh into wings, nose, tail and core along ragged lines.</summary>
    public static class WreckMesh
    {
        /// <summary>Middles of the pieces, as shares of the mesh's half size. The first is the core.</summary>
        private static readonly Vector3[] Seeds =
        {
            new Vector3(0.05f, 0f, -0.05f), new Vector3(-0.68f, 0f, -0.25f), new Vector3(0.62f, 0f, -0.3f), new Vector3(0f, 0f, 0.72f), new Vector3(-0.08f, 0f, -0.78f),
        };

        public static int Count => Seeds.Length;

        /// <summary>One piece, moved so that it turns around its own middle. "centre" is where that was.</summary>
        public static Mesh Piece(Mesh source, int index, out Vector3 centre)
        {
            Mesh piece = Object.Instantiate(source);
            piece.name = source.name + "_Piece" + index;
            Vector3[] vertices = source.vertices;
            Bounds bounds = source.bounds;
            List<int> kept = new List<int>();
            Vector3 sum = Vector3.zero;
            int used = 0;
            for (int part = 0; part < source.subMeshCount; part++)
            {
                int[] triangles = source.GetTriangles(part);
                kept.Clear();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 middle = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                    if (Nearest(middle, bounds) != index) continue;
                    for (int k = 0; k < 3; k++) kept.Add(triangles[i + k]);
                    sum += middle;
                    used++;
                }
                piece.SetTriangles(kept, part);
            }
            centre = used > 0 ? sum / used : bounds.center;
            for (int i = 0; i < vertices.Length; i++) vertices[i] -= centre;
            piece.vertices = vertices;
            piece.RecalculateBounds();
            return piece;
        }

        private static int Nearest(Vector3 point, Bounds bounds)
        {
            Vector3 half = bounds.extents, p = point - bounds.center;
            p = new Vector3(p.x / Mathf.Max(half.x, 0.01f), 0f, p.z / Mathf.Max(half.z, 0.01f));
            p.x += Mathf.Sin(point.z * 2.3f) * 0.05f; // ragged
            p.z += Mathf.Sin(point.x * 2.9f) * 0.05f;
            int best = 0;
            for (int i = 1; i < Seeds.Length; i++) if ((p - Seeds[i]).sqrMagnitude < (p - Seeds[best]).sqrMagnitude) best = i;
            return best;
        }
    }
}
