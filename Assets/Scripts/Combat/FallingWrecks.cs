using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Destroyed drones: after the hit they burn on, explode again a few times, break in two and
    /// crash. All objects are made up front, so a kill never causes a hitch.
    /// </summary>
    public sealed class FallingWrecks : MonoBehaviour
    {
        private const int PoolSize = 6;
        private const float MaxTime = 16f, SmokeInterval = 0.05f, Gravity = 14f;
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
            public Vector3 Velocity, Tumble;
            public float NextSmoke, FireSize;
            public bool Main;
        }

        private sealed class Wreck
        {
            public readonly Piece Hull = new Piece { FireSize = 4.2f, Main = true }, Wing = new Piece { FireSize = 2.6f };
            public readonly KillSequence Sequence = new KillSequence();
            public float Age;
        }

        private readonly Wreck[] _pool = new Wreck[PoolSize];
        private readonly System.Random _random = new System.Random();
        private Mesh _left, _right;
        private int _next;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_left != null) Destroy(_left);
            if (_right != null) Destroy(_right);
        }

        private void Start()
        {
            if (PracticeTarget.All.Count == 0) return;
            MeshFilter source = PracticeTarget.All[0].Visual.GetComponentInChildren<MeshFilter>(true);
            if (source == null) return;
            _left = WreckMesh.Half(source.sharedMesh, false);
            _right = WreckMesh.Half(source.sharedMesh, true);

            // Charred metal that still glows a little.
            MaterialPropertyBlock charred = new MaterialPropertyBlock();
            charred.SetColor(ColorId, new Color(0.07f, 0.065f, 0.06f));
            charred.SetColor(EmissionId, new Color(0.22f, 0.05f, 0.01f));
            Material[] materials = source.GetComponent<MeshRenderer>().sharedMaterials;
            for (int i = 0; i < PoolSize; i++)
            {
                _pool[i] = new Wreck();
                _pool[i].Hull.Body = CreatePiece("Wreck_" + i, _left, materials, charred, source.transform.lossyScale);
                _pool[i].Wing.Body = CreatePiece("WreckWing_" + i, _right, materials, charred, source.transform.lossyScale);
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
            wreck.Sequence.Start(_random);
            Launch(wreck.Hull, visual, velocity * 0.8f + Random.insideUnitSphere * 10f, Random.onUnitSphere * Random.Range(60f, 150f));
            Launch(wreck.Wing, visual, wreck.Hull.Velocity, wreck.Hull.Tumble);
        }

        private static void Launch(Piece piece, Transform at, Vector3 velocity, Vector3 tumble)
        {
            piece.Body.SetPositionAndRotation(at.position, at.rotation);
            piece.Velocity = velocity;
            piece.Tumble = tumble;
            piece.NextSmoke = 0f;
            piece.Body.gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PoolSize; i++)
            {
                Wreck wreck = _pool[i];
                if (wreck == null || (!Falling(wreck.Hull) && !Falling(wreck.Wing))) continue;
                wreck.Age += dt;
                if (Falling(wreck.Hull)) Follow(wreck);
                Move(wreck.Hull, wreck.Age, dt);
                Move(wreck.Wing, wreck.Age, dt);
            }
        }

        private static bool Falling(Piece piece) => piece.Body.gameObject.activeSelf;

        /// <summary>The explosions after the hit, ending with the one that tears the wreck apart.</summary>
        private void Follow(Wreck wreck)
        {
            Piece hull = wreck.Hull;
            while (wreck.Sequence.TakeBlast(wreck.Age))
            {
                if (explosions != null) explosions.ExplodeInAir(ExplosionKind.Secondary, hull.Body.TransformPoint(Random.insideUnitSphere * 4f), hull.Velocity);
            }
            if (!wreck.Sequence.TakeBreakUp(wreck.Age)) return;
            if (explosions != null) explosions.ExplodeInAir(ExplosionKind.DroneKill, hull.Body.position, hull.Velocity);
            Vector3 apart = hull.Body.right * Random.Range(14f, 24f);
            hull.Velocity -= apart * 0.4f;
            hull.Tumble *= 1.6f;
            if (!Falling(wreck.Wing)) return;
            wreck.Wing.Velocity = hull.Velocity + apart + Vector3.up * Random.Range(4f, 14f);
            wreck.Wing.Tumble = Random.onUnitSphere * Random.Range(260f, 480f);
        }

        private void Move(Piece piece, float age, float dt)
        {
            if (!Falling(piece)) return;
            Transform t = piece.Body;
            piece.Velocity += Vector3.down * (Gravity * dt);
            Vector3 step = piece.Velocity * dt;
            if (Physics.Raycast(t.position, step.normalized, out RaycastHit hit, step.magnitude + 1f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PracticeTarget>() == null)
            {
                if (explosions != null) explosions.ExplodeOnSurface(hit, piece.Main);
                piece.Body.gameObject.SetActive(false);
                return;
            }

            t.position += step;
            t.Rotate(piece.Tumble * dt, Space.World);
            piece.NextSmoke -= dt;
            if (piece.NextSmoke <= 0f)
            {
                piece.NextSmoke = SmokeInterval;
                if (explosions != null) explosions.WreckFire(t.position, piece.Velocity, piece.FireSize);
            }
            if (age > MaxTime || t.position.y < -60f) piece.Body.gameObject.SetActive(false);
        }
    }
}
