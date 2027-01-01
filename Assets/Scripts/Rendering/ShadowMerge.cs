using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Rendering
{
    /// <summary>
    /// Draws the same shadows with far fewer draw calls. A block of houses has up to 15 materials, and the sun
    /// draws each of them into each shadow map, although a shadow has no colour. At the start of Play every block gets
    /// a stand-in that only casts shadows: all walls as one piece, all trees as another. The block
    /// itself stops casting. Nothing is changed in the scene or in the assets.
    /// </summary>
    public sealed class ShadowMerge : MonoBehaviour
    {
        private const string Walls = "JetWars/City", Trees = "JetWars/Foliage";
        private const int WorthIt = 2; // draw calls saved per shadow map
        private const float BudgetMs = 2f;
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff"), CullId = Shader.PropertyToID("_Cull");

        private struct Pair { public MeshRenderer Block, StandIn; public ShadowCastingMode Before; }

        private readonly List<Pair> _pairs = new List<Pair>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>(), _newPoints = new List<Vector3>(), _newNormals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>(), _newUvs = new List<Vector2>();
        private readonly List<int> _part = new List<int>(), _walls = new List<int>(), _trees = new List<int>();
        private readonly List<Material> _materials = new List<Material>();
        private int[] _place = new int[0];
        private bool _on = true;

        public static ShadowMerge Current { get; private set; }
        /// <summary>True once every block has its stand-in.</summary>
        public bool Ready { get; private set; }
        /// <summary>Draw calls saved each time the whole world is drawn into a shadow map.</summary>
        public int Saved { get; private set; }

        /// <summary>Off = every block casts its own shadow again, as before. For comparing.</summary>
        public bool On
        {
            get => _on;
            set
            {
                _on = value;
                foreach (Pair pair in _pairs) Show(pair);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            new GameObject("ShadowMerge") { hideFlags = HideFlags.DontSave }.AddComponent<ShadowMerge>();
        }

        private void OnEnable()
        {
            Current = this;
        }

        private IEnumerator Start()
        {
            MeshRenderer[] all = FindObjectsByType<MeshRenderer>();
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (MeshRenderer block in all)
            {
                if (block != null && Fits(block)) Merge(block);
                if (watch.Elapsed.TotalMilliseconds < BudgetMs) continue;
                yield return null;
                watch.Restart();
            }
            Ready = true;
            Debug.Log("[JetWars] Schatten zusammengefasst: " + _pairs.Count + " Blöcke, " + Saved + " Zeichenaufrufe weniger je Schattenkarte.");
        }

        private void OnDestroy()
        {
            On = false;
            foreach (Pair pair in _pairs) if (pair.StandIn != null) Destroy(pair.StandIn.gameObject);
            foreach (Mesh mesh in _meshes) Destroy(mesh);
            if (Current == this) Current = null;
        }

        /// <summary>Only things that stand still for good: no script, body or distance switch on them or above them.</summary>
        private static bool Fits(MeshRenderer block)
        {
            return block.enabled && block.shadowCastingMode == ShadowCastingMode.On
                && block.GetComponentInParent<MonoBehaviour>(true) == null
                && block.GetComponentInParent<LODGroup>(true) == null
                && block.GetComponentInParent<Rigidbody>(true) == null;
        }

        private void Merge(MeshRenderer block)
        {
            if (!block.TryGetComponent(out MeshFilter filter)) return;
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            block.GetSharedMaterials(_materials);
            if (_materials.Count != mesh.subMeshCount) return;

            Material wall = null, tree = null;
            int parts = 0;
            _walls.Clear();
            _trees.Clear();
            for (int i = 0; i < _materials.Count; i++)
            {
                Material material = _materials[i];
                if (material == null || mesh.GetTopology(i) != MeshTopology.Triangles) return;
                mesh.GetIndices(_part, i);
                if (_part.Count == 0) continue;
                bool leaves = material.shader.name == Trees;
                // Anything that casts in a way of its own keeps the whole block as it is.
                if (!leaves && (material.shader.name != Walls || material.GetFloat(CutoffId) <= 0.1f || material.GetFloat(CullId) != 2f)) return;
                if (leaves && tree != null && tree != material) return;
                if (leaves) tree = material;
                else wall = material;
                (leaves ? _trees : _walls).AddRange(_part);
                parts++;
            }
            int left = (wall != null ? 1 : 0) + (tree != null ? 1 : 0);
            if (parts - left < WorthIt) return;

            mesh.GetVertices(_points);
            mesh.GetNormals(_normals);
            mesh.GetUVs(0, _uvs);
            if (_normals.Count != _points.Count || (tree != null && _uvs.Count != _points.Count)) return;
            Mesh merged = Build(mesh, tree != null);
            _meshes.Add(merged);

            GameObject go = new GameObject(block.name + "_Shadow") { hideFlags = HideFlags.DontSave, layer = block.gameObject.layer };
            go.transform.SetParent(block.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = merged;
            MeshRenderer standIn = go.AddComponent<MeshRenderer>();
            standIn.sharedMaterials = wall != null && tree != null ? new[] { wall, tree } : new[] { wall != null ? wall : tree };
            standIn.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            standIn.receiveShadows = false;
            standIn.lightProbeUsage = LightProbeUsage.Off;
            standIn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            standIn.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            standIn.renderingLayerMask = block.renderingLayerMask;
            Pair pair = new Pair { Block = block, StandIn = standIn, Before = block.shadowCastingMode };
            _pairs.Add(pair);
            Saved += parts - left;
            Show(pair);
        }

        private void Show(in Pair pair)
        {
            if (pair.Block != null) pair.Block.shadowCastingMode = _on ? ShadowCastingMode.Off : pair.Before;
            if (pair.StandIn != null) pair.StandIn.enabled = _on;
        }

        /// <summary>Only the points that are used, and only what the shadow passes read. Trees need their pictures (uv).</summary>
        private Mesh Build(Mesh source, bool withUvs)
        {
            if (_place.Length < _points.Count) _place = new int[_points.Count];
            System.Array.Clear(_place, 0, _points.Count); // 0 = not taken over yet, otherwise the new number plus 1
            _newPoints.Clear();
            _newNormals.Clear();
            _newUvs.Clear();
            Renumber(_walls, withUvs);
            Renumber(_trees, withUvs);

            Mesh merged = new Mesh { name = source.name + "_Shadow", hideFlags = HideFlags.DontSave };
            merged.indexFormat = _newPoints.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            merged.SetVertices(_newPoints);
            merged.SetNormals(_newNormals);
            if (withUvs) merged.SetUVs(0, _newUvs);
            merged.subMeshCount = (_walls.Count > 0 ? 1 : 0) + (_trees.Count > 0 ? 1 : 0);
            int at = 0;
            if (_walls.Count > 0) merged.SetIndices(_walls, MeshTopology.Triangles, at++, false);
            if (_trees.Count > 0) merged.SetIndices(_trees, MeshTopology.Triangles, at, false);
            merged.bounds = source.bounds;
            merged.UploadMeshData(true);
            return merged;
        }

        private void Renumber(List<int> indices, bool withUvs)
        {
            for (int i = 0; i < indices.Count; i++)
            {
                int old = indices[i];
                if (_place[old] == 0)
                {
                    _newPoints.Add(_points[old]);
                    _newNormals.Add(_normals[old]);
                    if (withUvs) _newUvs.Add(_uvs[old]);
                    _place[old] = _newPoints.Count;
                }
                indices[i] = _place[old] - 1;
            }
        }
    }
}
