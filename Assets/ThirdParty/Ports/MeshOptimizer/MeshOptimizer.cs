// C# port of meshopt_optimizeVertexCache and meshopt_optimizeVertexFetch (MIT, Copyright 2016-2026 Arseny Kapoulkine,
// https://github.com/zeux/meshoptimizer, f098fa6). For meshes made while playing, where the editor library is missing.
using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Ports.MeshOptimizer
{
    public static class MeshOptimizer
    {
        private const int CacheSize = 16, ValenceMax = 8;
        private static readonly float[] CacheScore =
        {
            0f, 0.779f, 0.791f, 0.789f, 0.981f, 0.843f, 0.726f, 0.847f, 0.882f, 0.867f, 0.799f, 0.642f, 0.613f, 0.600f, 0.568f, 0.372f, 0.234f,
        };
        private static readonly float[] LiveScore = { 0f, 0.995f, 0.713f, 0.450f, 0.404f, 0.059f, 0.005f, 0.147f, 0.006f };

        /// <summary>Orders triangles so that the graphics card can use computed vertices again.</summary>
        public static int[] OptimizeVertexCache(IReadOnlyList<int> indices, int vertexCount)
        {
            int indexCount = indices.Count, faces = indexCount / 3;
            int[] result = new int[indexCount];
            if (indexCount == 0 || vertexCount == 0) return result;

            // Which triangles use a vertex.
            int[] live = new int[vertexCount], offsets = new int[vertexCount], data = new int[indexCount];
            for (int i = 0; i < indexCount; i++) live[indices[i]]++;
            for (int i = 0, offset = 0; i < vertexCount; offset += live[i++]) offsets[i] = offset;
            for (int i = 0; i < indexCount; i++) data[offsets[indices[i]]++] = i / 3;
            for (int i = 0; i < vertexCount; i++) offsets[i] -= live[i];

            bool[] emitted = new bool[faces];
            float[] vertexScores = new float[vertexCount], triangleScores = new float[faces];
            for (int i = 0; i < vertexCount; i++) vertexScores[i] = Score(-1, live[i]);
            for (int i = 0; i < faces; i++) triangleScores[i] = vertexScores[indices[i * 3]] + vertexScores[indices[i * 3 + 1]] + vertexScores[indices[i * 3 + 2]];

            int[] cache = new int[CacheSize + 4], next = new int[CacheSize + 4];
            int cached = 0, current = 0, cursor = 1, written = 0;
            while (current >= 0)
            {
                int a = indices[current * 3], b = indices[current * 3 + 1], c = indices[current * 3 + 2];
                result[written++] = a;
                result[written++] = b;
                result[written++] = c;
                emitted[current] = true;
                triangleScores[current] = 0f;

                int write = 0;
                next[write++] = a;
                next[write++] = b;
                next[write++] = c;
                for (int i = 0; i < cached; i++)
                {
                    int index = cache[i];
                    if (index != a && index != b && index != c) next[write++] = index;
                }
                (cache, next) = (next, cache);
                cached = Mathf.Min(write, CacheSize);

                for (int k = 0; k < 3; k++)
                {
                    int index = indices[current * 3 + k], first = offsets[index], count = live[index];
                    for (int i = first; i < first + count; i++)
                    {
                        if (data[i] != current) continue;
                        data[i] = data[first + count - 1];
                        live[index]--;
                        break;
                    }
                }

                int best = -1;
                float bestScore = 0f;
                for (int i = 0; i < write; i++)
                {
                    int index = cache[i];
                    if (live[index] == 0) continue;
                    float score = Score(i >= CacheSize ? -1 : i, live[index]), change = score - vertexScores[index];
                    vertexScores[index] = score;
                    for (int k = offsets[index]; k < offsets[index] + live[index]; k++)
                    {
                        float triangle = triangleScores[data[k]] + change;
                        triangleScores[data[k]] = triangle;
                        if (bestScore >= triangle) continue;
                        best = data[k];
                        bestScore = triangle;
                    }
                }
                current = best;
                if (current >= 0) continue;
                // Dead end: go on with the next triangle in the original order.
                while (cursor < faces && emitted[cursor]) cursor++;
                if (cursor < faces) current = cursor;
            }
            return result;
        }

        /// <summary>Order of the vertices as the triangles need them; unused ones drop out. Renumbers "indices".</summary>
        /// <returns>For every new vertex its old number.</returns>
        public static List<int> OptimizeVertexFetch(int[] indices, int vertexCount)
        {
            int[] remap = new int[vertexCount];
            List<int> order = new List<int>(vertexCount);
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i];
                if (remap[index] == 0)
                {
                    order.Add(index);
                    remap[index] = order.Count; // number + 1
                }
                indices[i] = remap[index] - 1;
            }
            return order;
        }

        private static float Score(int cachePosition, int live) => CacheScore[1 + cachePosition] + LiveScore[Mathf.Min(live, ValenceMax)];
    }
}
