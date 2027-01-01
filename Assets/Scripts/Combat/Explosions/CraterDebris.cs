using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Clods, rubble and charred trunks that stay lying around an impact. One mesh per impact, made
    /// once at the start; a new impact only moves its points. The oldest heap is used again.
    /// </summary>
    public sealed class CraterDebris
    {
        private const int Heaps = 24, Lumps = 64, Trunks = 14, LumpPoints = 6, TrunkPoints = 8;
        private const int Points = Lumps * LumpPoints + Trunks * TrunkPoints;
        private static readonly Vector3[] Lump = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        private static readonly int[] LumpFaces = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };
        private static readonly int[] TrunkFaces = { 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7, 4, 5, 6, 4, 6, 7, 0, 3, 2, 0, 2, 1 };

        private readonly Mesh[] _meshes = new Mesh[Heaps];
        private readonly Renderer[] _renderers = new Renderer[Heaps];
        private readonly Vector3[] _points = new Vector3[Points], _normals = new Vector3[Points];
        private int _next;

        public CraterDebris(Transform parent, Material material)
        {
            int[] faces = new int[Lumps * LumpFaces.Length + Trunks * TrunkFaces.Length];
            int at = 0;
            for (int i = 0; i < Lumps; i++) foreach (int corner in LumpFaces) faces[at++] = i * LumpPoints + corner;
            for (int i = 0; i < Trunks; i++) foreach (int corner in TrunkFaces) faces[at++] = Lumps * LumpPoints + i * TrunkPoints + corner;
            for (int i = 0; i < Heaps; i++)
            {
                Mesh mesh = new Mesh { name = "CraterDebris", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetTriangles(faces, 0);
                GameObject go = new GameObject("CraterDebris_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.enabled = false;
                _meshes[i] = mesh;
                _renderers[i] = renderer;
            }
        }

        public void Scatter(Vector3 position, Vector3 normal, float radius, bool wall)
        {
            Renderer heap = _renderers[_next];
            Mesh mesh = _meshes[_next];
            _next = (_next + 1) % Heaps;
            // What breaks off a wall comes down in front of it.
            Vector3 centre = wall ? position + Vector3.ProjectOnPlane(normal, Vector3.up).normalized * (radius * 0.25f) : position;
            for (int i = 0; i < Lumps; i++)
            {
                // Dense at the rim of the crater, thinner further out; most pieces are small.
                float far = radius * Mathf.Lerp(0.12f, 0.95f, Mathf.Pow(Random.value, 1.6f));
                float size = Mathf.Lerp(0.9f, radius * 0.055f, Mathf.Pow(Random.value, 3f));
                bool found = Ground(centre, far, radius, out Vector3 foot, out Vector3 _);
                PlaceLump(i * LumpPoints, foot, found ? size : 0f);
            }
            for (int i = 0; i < Trunks; i++)
            {
                float far = radius * Random.Range(0.25f, 0.8f);
                bool found = Ground(centre, far, radius, out Vector3 foot, out Vector3 up) && !wall;
                // Trunks point away from the blast.
                Vector3 away = Vector3.ProjectOnPlane(foot - centre, up).normalized;
                away = Quaternion.AngleAxis(Random.Range(-35f, 35f), up) * away;
                PlaceTrunk(Lumps * LumpPoints + i * TrunkPoints, foot, away, up, found ? Random.Range(7f, 15f) : 0f, Random.Range(0.35f, 0.7f));
            }
            Transform body = heap.transform;
            body.SetPositionAndRotation(centre, Quaternion.identity);
            for (int i = 0; i < Points; i++) _points[i] -= centre;
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.RecalculateBounds();
            heap.enabled = true;
        }

        public void Dispose()
        {
            foreach (Mesh mesh in _meshes)
            {
                if (Application.isPlaying) Object.Destroy(mesh);
                else Object.DestroyImmediate(mesh);
            }
        }

        private static bool Ground(Vector3 centre, float far, float radius, out Vector3 foot, out Vector3 up)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 from = centre + new Vector3(Mathf.Cos(angle) * far, radius * 0.6f, Mathf.Sin(angle) * far);
            bool found = Physics.Raycast(from, Vector3.down, out RaycastHit hit, radius * 0.6f + 400f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > -1f;
            foot = found ? hit.point : centre;
            up = found ? hit.normal : Vector3.up;
            return found;
        }

        private void PlaceLump(int first, Vector3 foot, float size)
        {
            Quaternion turn = Random.rotation;
            for (int i = 0; i < LumpPoints; i++)
            {
                Vector3 corner = turn * (Lump[i] * Random.Range(0.55f, 1.15f));
                _points[first + i] = foot + corner * size;
                _normals[first + i] = corner.normalized;
            }
        }

        private void PlaceTrunk(int first, Vector3 foot, Vector3 along, Vector3 up, float length, float thick)
        {
            Vector3 side = Vector3.Cross(up, along);
            for (int i = 0; i < TrunkPoints; i++)
            {
                bool end = i >= 4;
                int corner = i % 4;
                Vector3 outward = (corner == 0 || corner == 3 ? -side : side) + (corner < 2 ? -up : up);
                _points[first + i] = length <= 0f ? foot : foot + up * thick + outward * (thick * (end ? 0.45f : 1f)) + along * (end ? length : 0f);
                _normals[first + i] = outward.normalized;
            }
        }
    }
}
