using System;
using JetWars.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.World
{
    /// <summary>
    /// Cars and boats moving along fixed lanes. Nothing is simulated: every position follows from the
    /// time, and only lanes near the camera are drawn (GPU instancing), so thousands of vehicles stay cheap.
    /// </summary>
    public sealed class TrafficSystem : MonoBehaviour
    {
        [Serializable]
        public struct Lane
        {
            /// <summary>Points at equal distances of <see cref="step"/> metres.</summary>
            public Vector3[] points;
            public float step;
            public float speed;
            public float spacing;
            public float visibleDistance;
            public int firstMesh;
            public int meshCount;
        }

        private const int BatchSize = 500;

        [SerializeField] private Mesh[] meshes;
        [SerializeField] private Material material;
        [SerializeField] private Lane[] lanes;
        [Tooltip("Foam drawn behind every vehicle from this mesh index on (the boats).")]
        [SerializeField] private int firstBoat = 9;
        [SerializeField] private Mesh wakeMesh;
        [SerializeField] private Material wakeMaterial;

        /// <summary>Beyond this a car is a few pixels high and too small for contact shadows (SSAO).</summary>
        private const float TinyBeyond = 600f;
        /// <summary>The camera may still turn after this script has run, so the edge of the picture is wider by this share of the distance.</summary>
        private const float TurnMargin = 0.07f;

        /// <summary>False = every car of a lane in view is drawn in every pass, as before. For comparing.</summary>
        public static bool Lean { get; set; } = true;

        private Material _tiny;
        private float[] _radius;
        // For every mesh one batch, and after all of them one more for its tiny, distant cars.
        private Matrix4x4[][] _batches;
        private int[] _counts;
        private Bounds[] _bounds;
        private readonly Plane[] _planes = new Plane[6];
        private RenderParams _render;
        private RenderParams _wakeRender;

#if UNITY_EDITOR
        /// <summary>Used by the scene builder.</summary>
        public void SetLanes(Lane[] value)
        {
            lanes = value;
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Lean = true;
        }

        private void OnDestroy()
        {
            if (_tiny != null) Destroy(_tiny);
        }

        private void Start()
        {
            if (meshes == null || material == null || lanes == null)
            {
                enabled = false;
                return;
            }
            _batches = new Matrix4x4[meshes.Length * 2][];
            _counts = new int[meshes.Length * 2];
            for (int i = 0; i < _batches.Length; i++) _batches[i] = new Matrix4x4[BatchSize];
            _radius = new float[meshes.Length];
            for (int i = 0; i < meshes.Length; i++) _radius[i] = meshes[i].bounds.center.magnitude + meshes[i].bounds.extents.magnitude;
            // The same paint without the extra pass for depth and normals: cars far away are drawn once instead of twice.
            _tiny = new Material(material) { name = material.name + "_Tiny" };
            _tiny.SetShaderPassEnabled("DepthNormals", false);
            _tiny.SetShaderPassEnabled("DepthOnly", false);
            _bounds = new Bounds[lanes.Length];
            for (int i = 0; i < lanes.Length; i++)
            {
                Bounds bounds = new Bounds(lanes[i].points[0], Vector3.one * 20f);
                foreach (Vector3 p in lanes[i].points) bounds.Encapsulate(p);
                bounds.Expand(20f);
                _bounds[i] = bounds;
            }
            _render = new RenderParams(material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 20000f),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                layer = WaterMirror.UnmirroredLayer,
            };
            if (wakeMaterial != null) _wakeRender = new RenderParams(wakeMaterial) { worldBounds = _render.worldBounds, shadowCastingMode = ShadowCastingMode.Off, layer = WaterMirror.UnmirroredLayer };
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null) return;
            Vector3 eye = view.transform.position;
            GeometryUtility.CalculateFrustumPlanes(view, _planes);

            for (int i = 0; i < lanes.Length; i++)
            {
                float range = lanes[i].visibleDistance;
                if (_bounds[i].SqrDistance(eye) > range * range || !GeometryUtility.TestPlanesAABB(_planes, _bounds[i])) continue;
                AddLane(ref lanes[i], i, eye, range * range);
            }
            for (int i = 0; i < _batches.Length; i++) Flush(i);
        }

        private void AddLane(ref Lane lane, int seed, Vector3 eye, float range)
        {
            float length = (lane.points.Length - 1) * lane.step;
            int vehicles = Mathf.Max(1, (int)(length / lane.spacing));
            float travelled = Time.time * lane.speed;
            for (int i = 0; i < vehicles; i++)
            {
                // Irregular gaps, but a fixed order, so nobody drives through anybody else.
                uint hash = (uint)(i * 73856093 ^ seed * 19349663);
                float jitter = (hash >> 8 & 255) / 255f * 0.65f;
                float distance = Mathf.Repeat((i + jitter) * length / vehicles + travelled, length);
                int segment = Mathf.Min(lane.points.Length - 2, (int)(distance / lane.step));
                Vector3 a = lane.points[segment], b = lane.points[segment + 1];
                Vector3 position = Vector3.LerpUnclamped(a, b, distance / lane.step - segment);
                float away = (position - eye).sqrMagnitude;
                if (away > range) continue;
                int mesh = lane.firstMesh + (int)((hash >> 16) % (uint)lane.meshCount);
                if (Lean && !InPicture(position, _radius[mesh] + Mathf.Sqrt(away) * TurnMargin)) continue;

                // Grow and shrink at the ends of the lane instead of popping.
                float scale = Mathf.Clamp01(Mathf.Min(distance, length - distance) / 12f);
                if (scale < 0.05f) continue;
                if (Lean && mesh < firstBoat && away > TinyBeyond * TinyBeyond) mesh += meshes.Length;
                _batches[mesh][_counts[mesh]++] = Matrix4x4.TRS(position, Quaternion.LookRotation(b - a), new Vector3(scale, scale, scale));
                if (_counts[mesh] == BatchSize) Flush(mesh);
            }
        }

        private bool InPicture(Vector3 position, float radius)
        {
            // Left, right, bottom, top. The lane as a whole was checked against all six.
            for (int i = 0; i < 4; i++) if (_planes[i].GetDistanceToPoint(position) < -radius) return false;
            return true;
        }

        private void Flush(int mesh)
        {
            if (_counts[mesh] > 0)
            {
                bool tiny = mesh >= meshes.Length;
                _render.material = tiny ? _tiny : material;
                Graphics.RenderMeshInstanced(_render, meshes[tiny ? mesh - meshes.Length : mesh], 0, _batches[mesh], _counts[mesh]);
                if (!tiny && mesh >= firstBoat && wakeMesh != null && wakeMaterial != null)
                {
                    // The wake is one metre long and wide; stretch it to the size of the boat.
                    Vector3 size = meshes[mesh].bounds.size;
                    Matrix4x4 stretch = Matrix4x4.Scale(new Vector3(size.x * 2.6f, 1f, size.z * 2.4f));
                    for (int i = 0; i < _counts[mesh]; i++) _batches[mesh][i] *= stretch;
                    Graphics.RenderMeshInstanced(_wakeRender, wakeMesh, 0, _batches[mesh], _counts[mesh]);
                }
            }
            _counts[mesh] = 0;
        }
    }
}
