using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JetWars.Combat
{
    /// <summary>
    /// Real holes in the ground. The terrain shader leaves out what lies inside a crater
    /// (JwClipCraters in Damage.hlsl) and a mesh made while playing fills the gap. Only what is seen
    /// changes: the collider keeps the old ground, so jets and rounds still meet it there.
    /// </summary>
    public sealed class Craters
    {
        private const int Most = 32;
        private const float Deeper = 1.12f, MostGrowth = 1.4f, MapSize = 9000f;
        private static readonly int CratersId = Shader.PropertyToID("_JwCraters"), EntryId = Shader.PropertyToID("_CraterEntry");

        private sealed class Crater
        {
            public int Entry = -1, Order;
            public Vector3 Centre;
            public float Radius, Growth = 1f;
            public CraterShape Shape = new CraterShape();
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Material Material;
        }

        private struct Order
        {
            public Vector3 Place;
            public float DamageRadius;
            public int Entry;
        }

        private readonly Crater[] _craters = new Crater[Most];
        private readonly Vector4[] _holes = new Vector4[DamageMap.Capacity];
        private readonly Queue<Order> _waiting = new Queue<Order>();
        private readonly Collider[] _near = new Collider[24];
        private readonly List<Vector2> _uv = new List<Vector2>();
        private CraterShape _spare = new CraterShape();
        private Crater _building;
        private Material _ground;
        private Task<bool> _work;
        private int _order;
        private Vector3 _centre;

        /// <summary>A crater has opened: centre and radius. Things lying there have to settle.</summary>
        public event Action<Vector3, float> Opened;

        public int Count { get; private set; }

        public Craters(Transform parent)
        {
            for (int i = 0; i < Most; i++)
            {
                GameObject go = new GameObject("Crater_" + i);
                go.transform.SetParent(parent, false);
                Crater crater = new Crater { Mesh = new Mesh { name = "Crater", hideFlags = HideFlags.HideAndDontSave } };
                crater.Mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = crater.Mesh;
                crater.Renderer = go.AddComponent<MeshRenderer>();
                crater.Renderer.shadowCastingMode = ShadowCastingMode.On;
                crater.Renderer.enabled = false;
                _craters[i] = crater;
            }
            Publish();
        }

        /// <summary>Orders a crater for an entry of the damage map. It opens a few frames later.</summary>
        public void Dig(Vector3 place, float damageRadius, int entry)
        {
            // The entry may have been given away to a new place.
            Crater old = Find(entry);
            if (old != null && Flat(old.Centre - place) > old.Radius) Close(old);
            if (_waiting.Count < 16) _waiting.Enqueue(new Order { Place = place, DamageRadius = damageRadius, Entry = entry });
        }

        public void Step()
        {
            if (_work != null)
            {
                if (!_work.IsCompleted) return;
                bool built = _work.Status == TaskStatus.RanToCompletion && _work.Result;
                if (_work.IsFaulted) Debug.LogException(_work.Exception);
                _work = null;
                if (built) Open();
                else if (_building.Entry >= 0 && !_building.Renderer.enabled) _building.Entry = -1;
                _building = null;
            }
            // One per frame: measuring the ground takes over a thousand rays.
            if (_waiting.Count > 0) Start(_waiting.Dequeue());
        }

        /// <summary>Waits for everything ordered, for pictures outside Play mode.</summary>
        public void Finish()
        {
            while (_work != null || _waiting.Count > 0)
            {
                _work?.Wait();
                Step();
            }
        }

        public void Dispose()
        {
            try { _work?.Wait(); }
            catch (AggregateException) { } // reported by Step or no longer of interest
            _work = null;
            _waiting.Clear();
            foreach (Crater crater in _craters)
            {
                Discard(crater.Mesh);
                Discard(crater.Material);
            }
            Array.Clear(_holes, 0, _holes.Length);
            Publish();
        }

        /// <summary>Lowers a place to the floor of the crater it lies in. "up" then follows the slope.</summary>
        public bool Settle(ref Vector3 place, ref Vector3 up)
        {
            Crater crater = At(place.x, place.z);
            if (crater == null) return false;
            float x = place.x - crater.Centre.x, z = place.z - crater.Centre.z;
            CraterShape shape = crater.Shape;
            place.y = crater.Centre.y + shape.FloorAt(x, z);
            up = new Vector3(shape.FloorAt(x - 1f, z) - shape.FloorAt(x + 1f, z), 2f, shape.FloorAt(x, z - 1f) - shape.FloorAt(x, z + 1f)).normalized;
            return true;
        }

        /// <summary>The newest crater over a place.</summary>
        private Crater At(float x, float z)
        {
            Crater best = null;
            foreach (Crater crater in _craters)
            {
                if (!crater.Renderer.enabled || (best != null && crater.Order < best.Order)) continue;
                float dx = x - crater.Centre.x, dz = z - crater.Centre.z;
                if (dx * dx + dz * dz < crater.Radius * crater.Radius) best = crater;
            }
            return best;
        }

        private Crater Find(int entry)
        {
            foreach (Crater crater in _craters) if (crater.Entry == entry) return crater;
            return null;
        }

        private void Start(in Order order)
        {
            Crater crater = Find(order.Entry);
            float growth = 1f;
            Vector3 centre = order.Place;
            if (crater != null)
            {
                // A further hit in the same place makes the same hole larger.
                if (crater.Growth >= MostGrowth) return;
                growth = crater.Growth * Deeper;
                centre = crater.Centre;
            }
            Vector2 size = CraterShape.SizeFor(order.DamageRadius) * growth;
            if (crater != null) size.x = Mathf.Max(size.x, crater.Radius * Deeper);
            if (!Measure(centre, size, crater, out RaycastHit ground)) return;

            if (crater == null)
            {
                crater = Free();
                crater.Entry = order.Entry;
            }
            crater.Growth = growth;
            _building = crater;
            _centre = ground.point;
            _ground = ground.collider.GetComponent<MeshRenderer>() is MeshRenderer renderer && renderer != null ? renderer.sharedMaterial : null;
            CraterShape shape = _spare;
            int seed = Mathf.RoundToInt(centre.x * 7f + centre.z * 13f);
            _work = Task.Run(() => shape.Build(seed));
        }

        /// <summary>Reads the ground around a place. False if something else stands there or it is no natural ground.</summary>
        private bool Measure(Vector3 centre, Vector2 size, Crater same, out RaycastHit middle)
        {
            if (!Physics.Raycast(centre + Vector3.up * 4f, Vector3.down, out middle, 30f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!IsGround(middle.collider) || middle.normal.y < 0.75f || !IsClear(middle.point, size.x)) return false;
            _spare.Begin(size.x, size.y);
            float above = size.x * 2f;
            for (int z = 0; z < CraterShape.Samples; z++)
            {
                for (int x = 0; x < CraterShape.Samples; x++)
                {
                    Vector3 from = middle.point + new Vector3(_spare.Offset(x), above, _spare.Offset(z));
                    Ray ray = new Ray(from, Vector3.down);
                    // Nearly always the same tile; only at its edge the others have to be asked.
                    if (!middle.collider.Raycast(ray, out RaycastHit hit, above * 3f)
                        && !(Physics.Raycast(ray, out hit, above * 3f, ~0, QueryTriggerInteraction.Ignore) && IsGround(hit.collider))) return false;
                    Vector3 place = hit.point, up = hit.normal;
                    // Inside an older crater its floor is the ground.
                    Crater older = At(place.x, place.z);
                    if (older != null && older != same) Settle(ref place, ref up);
                    _spare.Ground[z * CraterShape.Samples + x] = place.y - middle.point.y;
                }
            }
            return true;
        }

        private static bool IsGround(Collider collider) => collider.TryGetComponent(out World.TerrainSurface _);

        /// <summary>No house, runway or parked vehicle may end up over the hole. Whatever flies does not count.</summary>
        private bool IsClear(Vector3 place, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(place, radius, _near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider near = _near[i];
                if (!IsGround(near) && near.attachedRigidbody == null && near.GetComponentInParent<PracticeTarget>() == null) return false;
            }
            return true;
        }

        private Crater Free()
        {
            Crater oldest = null;
            foreach (Crater crater in _craters)
            {
                if (crater.Entry < 0) return crater;
                if (oldest == null || crater.Order < oldest.Order) oldest = crater;
            }
            Close(oldest);
            return oldest;
        }

        private void Close(Crater crater)
        {
            if (crater.Renderer.enabled) Count--;
            crater.Renderer.enabled = false;
            if (crater.Entry >= 0) _holes[crater.Entry] = Vector4.zero;
            crater.Entry = -1;
            crater.Growth = 1f;
            Publish();
        }

        private void Open()
        {
            Crater crater = _building;
            if (crater.Entry < 0) return; // closed in the meantime
            (crater.Shape, _spare) = (_spare, crater.Shape);
            CraterShape shape = crater.Shape;
            crater.Centre = _centre;
            crater.Radius = shape.Radius;
            crater.Order = ++_order;

            // The painted map of the terrain lies over the whole world.
            _uv.Clear();
            foreach (Vector3 v in shape.Vertices) _uv.Add(new Vector2((v.x + _centre.x) / MapSize + 0.5f, (v.z + _centre.z) / MapSize + 0.5f));
            Mesh mesh = crater.Mesh;
            mesh.Clear();
            mesh.SetVertices(shape.Vertices);
            mesh.SetNormals(shape.Normals);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateBounds();

            if (crater.Material == null && _ground != null) crater.Material = new Material(_ground) { name = "Crater", hideFlags = HideFlags.HideAndDontSave };
            if (crater.Material != null) crater.Material.SetFloat(EntryId, crater.Entry + 1);
            crater.Renderer.sharedMaterial = crater.Material;
            crater.Renderer.transform.position = _centre;
            if (!crater.Renderer.enabled) Count++;
            crater.Renderer.enabled = true;
            _holes[crater.Entry] = new Vector4(_centre.x, _centre.z, shape.Radius, crater.Order);
            Publish();
            Opened?.Invoke(_centre, shape.Radius);
        }

        private void Publish()
        {
            Shader.SetGlobalVectorArray(CratersId, _holes);
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static void Discard(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
