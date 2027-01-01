using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Destroyed drones: after the hit they burn on, explode again a few times, break into
    /// burning pieces and crash. All objects are made up front, so a kill never causes a hitch.
    /// </summary>
    public sealed class FallingWrecks : MonoBehaviour
    {
        private const int PoolSize = 6;
        private const float MaxTime = 16f, SmokeInterval = 0.08f, Gravity = 14f;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");

        public static FallingWrecks Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private ExplosionDirector explosions;

        private sealed class Piece
        {
            public Transform Body;
            /// <summary>Place in the unbroken drone, seen from the core.</summary>
            public Vector3 Offset;
            public Vector3 Velocity, Tumble;
            public float NextSmoke, FireSize;
        }

        private sealed class Wreck
        {
            /// <summary>The first is the core; the others hang on to it until the drone breaks apart.</summary>
            public readonly Piece[] Pieces = new Piece[WreckMesh.Count];
            public readonly KillSequence Sequence = new KillSequence();
            public float Age;
            public bool Whole, Active;
        }

        private readonly Wreck[] _pool = new Wreck[PoolSize];
        private readonly System.Random _random = new System.Random();
        private readonly Mesh[] _meshes = new Mesh[WreckMesh.Count];
        private Vector3 _core;
        private int _next;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (Mesh mesh in _meshes) if (mesh != null) Destroy(mesh);
        }

        private void Start()
        {
            if (PracticeTarget.All.Count == 0) return;
            MeshFilter source = PracticeTarget.All[0].Visual.GetComponentInChildren<MeshFilter>(true);
            if (source == null) return;
            Vector3[] centres = new Vector3[WreckMesh.Count];
            for (int i = 0; i < _meshes.Length; i++) _meshes[i] = WreckMesh.Piece(source.sharedMesh, i, out centres[i]);
            _core = PracticeTarget.All[0].Visual.InverseTransformPoint(source.transform.TransformPoint(centres[0]));

            // Charred metal that still glows a little.
            MaterialPropertyBlock charred = new MaterialPropertyBlock();
            charred.SetColor(ColorId, new Color(0.07f, 0.065f, 0.06f));
            charred.SetColor(EmissionId, new Color(0.22f, 0.05f, 0.01f));
            Material[] materials = source.GetComponent<MeshRenderer>().sharedMaterials;
            for (int i = 0; i < PoolSize; i++)
            {
                _pool[i] = new Wreck();
                for (int k = 0; k < WreckMesh.Count; k++)
                {
                    Vector3 scale = source.transform.lossyScale;
                    _pool[i].Pieces[k] = new Piece
                    {
                        Body = CreatePiece("Wreck_" + i + "_" + k, _meshes[k], materials, charred, scale),
                        Offset = Vector3.Scale(scale, centres[k] - centres[0]),
                        FireSize = k == 0 ? 5.5f : 3f,
                    };
                }
            }
        }

        private Transform CreatePiece(string name, Mesh mesh, Material[] materials, MaterialPropertyBlock block, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.SetPropertyBlock(block);
            go.SetActive(false);
            return go.transform;
        }

        public void Spawn(Transform visual, Vector3 velocity)
        {
            Wreck wreck = _pool[_next];
            _next = (_next + 1) % PoolSize;
            if (wreck == null) return;
            wreck.Age = 0f;
            wreck.Whole = wreck.Active = true;
            wreck.Sequence.Start(_random);
            Piece core = wreck.Pieces[0];
            core.Body.SetPositionAndRotation(visual.TransformPoint(_core), visual.rotation);
            core.Velocity = velocity * 0.8f + Random.insideUnitSphere * 10f;
            core.Tumble = Random.onUnitSphere * Random.Range(60f, 150f);
            foreach (Piece piece in wreck.Pieces)
            {
                piece.NextSmoke = Random.Range(0f, SmokeInterval);
                piece.Body.gameObject.SetActive(true);
            }
            Hold(wreck);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PoolSize; i++)
            {
                Wreck wreck = _pool[i];
                if (wreck == null || !wreck.Active) continue;
                wreck.Age += dt;
                if (wreck.Whole) Follow(wreck);
                wreck.Active = false;
                for (int k = 0; k < wreck.Pieces.Length; k++)
                {
                    Piece piece = wreck.Pieces[k];
                    if (!Falling(piece)) continue;
                    if (k == 0 || !wreck.Whole) Move(wreck, piece, k == 0, dt);
                    wreck.Active |= Falling(piece);
                }
                if (wreck.Whole) Hold(wreck);
            }
        }

        private static bool Falling(Piece piece) => piece.Body.gameObject.activeSelf;

        /// <summary>Keeps the pieces in their place around the core.</summary>
        private static void Hold(Wreck wreck)
        {
            Transform core = wreck.Pieces[0].Body;
            for (int k = 1; k < wreck.Pieces.Length; k++)
            {
                Piece piece = wreck.Pieces[k];
                piece.Body.SetPositionAndRotation(core.position + core.rotation * piece.Offset, core.rotation);
            }
        }

        /// <summary>The explosions after the hit, ending with the one that tears the wreck apart.</summary>
        private void Follow(Wreck wreck)
        {
            Piece core = wreck.Pieces[0];
            while (wreck.Sequence.TakeBlast(wreck.Age))
            {
                if (explosions != null) explosions.ExplodeInAir(ExplosionKind.Secondary, core.Body.position + Random.insideUnitSphere * 32f, core.Velocity);
            }
            if (!wreck.Sequence.TakeBreakUp(wreck.Age)) return;
            if (explosions != null) explosions.ExplodeInAir(ExplosionKind.DroneKill, core.Body.position, core.Velocity);
            wreck.Whole = false;
            core.Tumble *= 1.6f;
            for (int k = 1; k < wreck.Pieces.Length; k++)
            {
                Piece piece = wreck.Pieces[k];
                Vector3 apart = (core.Body.rotation * piece.Offset).normalized + Random.insideUnitSphere * 0.5f;
                piece.Velocity = core.Velocity + apart * Random.Range(22f, 52f) + Vector3.up * Random.Range(4f, 20f);
                piece.Tumble = Random.onUnitSphere * Random.Range(200f, 480f);
            }
        }

        private void Move(Wreck wreck, Piece piece, bool core, float dt)
        {
            Transform t = piece.Body;
            piece.Velocity += Vector3.down * (Gravity * dt);
            Vector3 step = piece.Velocity * dt;
            if (Physics.Raycast(t.position, step.normalized, out RaycastHit hit, step.magnitude + 1f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PracticeTarget>() == null)
            {
                Land(wreck, piece, core, hit);
                return;
            }

            t.position += step;
            t.Rotate(piece.Tumble * dt, Space.World);
            piece.NextSmoke -= dt;
            if (piece.NextSmoke <= 0f)
            {
                piece.NextSmoke = core ? SmokeInterval : SmokeInterval * 1.6f;
                if (explosions != null) explosions.WreckFire(t.position, piece.Velocity, piece.FireSize);
            }
            if (wreck.Age > MaxTime || t.position.y < -60f) t.gameObject.SetActive(false);
        }

        /// <summary>The core crashes with a large explosion, the small pieces only burn where they fall.</summary>
        private void Land(Wreck wreck, Piece piece, bool core, in RaycastHit hit)
        {
            if (explosions != null)
            {
                if (core) explosions.ExplodeOnSurface(hit, true);
                else explosions.LandPiece(hit, piece.FireSize);
            }
            piece.Body.gameObject.SetActive(false);
            if (!wreck.Whole) return;
            // Down before it broke apart: nothing is left of it.
            foreach (Piece other in wreck.Pieces) other.Body.gameObject.SetActive(false);
            wreck.Whole = false;
        }
    }
}
