using System;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Entry point for everything that blows up, burns or leaves rocket smoke. Picks the profile,
    /// runs the single fires one after another and tells sound and camera about the blast.
    /// </summary>
    public sealed class ExplosionDirector : MonoBehaviour
    {
        private const int MaxPending = 64;

        [Tooltip("One profile per kind of explosion (Assets/Settings/Explosions).")]
        [SerializeField] private ExplosionProfile[] profiles;
        [SerializeField] private FxMaterials materials;
        [SerializeField] private Material scorchMaterial;
        [SerializeField] private Mesh scorchBox;
        [Tooltip("Most fires burning at the same time. The oldest one dies down for a new one.")]
        [SerializeField, Range(2, 16)] private int maxFires = 8;
        [Tooltip("Height of rivers and sea. Hits below it splash instead of burning.")]
        [SerializeField] private float waterHeight = -1.2f;

        private struct Pending
        {
            public float At;
            public ExplosionProfile Profile;
            public Vector3 Position, Normal, Velocity;
        }

        private readonly Pending[] _pending = new Pending[MaxPending];
        private ExplosionProfile[] _byKind;
        private int _pendingCount;
        private float _time;
        private Transform _root;
        private FxLayers _layers;
        private ExplosionFx _fx;
        private BlastLights _lights;
        private GroundFires _fires;

        public event Action<Blast> Exploded;

        public int ParticleCount => _layers != null ? _layers.ParticleCount : 0;
        public int FireCount => _fires != null ? _fires.Slots.Burning : 0;
        /// <summary>Objects created for effects; stays the same however long the fight lasts.</summary>
        public int ObjectCount => _root != null ? _root.GetComponentsInChildren<Transform>(true).Length : 0;

        private void Awake()
        {
            Setup();
        }

        private void OnDestroy()
        {
            Release();
        }

        /// <summary>Counterpart to Setup for tools; Play mode calls it through OnDestroy.</summary>
        public void Release()
        {
            _lights?.Clear();
            _layers?.Dispose();
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }

        /// <summary>Creates all objects up front. Called by Awake, and by tools outside Play mode.</summary>
        public void Setup()
        {
            if (_root != null) return;
            _root = new GameObject("Effects").transform;
            _root.SetParent(transform, false);
            _byKind = new ExplosionProfile[Enum.GetValues(typeof(ExplosionKind)).Length];
            if (profiles != null)
            {
                foreach (ExplosionProfile profile in profiles) if (profile != null) _byKind[(int)profile.kind] = profile;
            }
            for (int i = 0; i < _byKind.Length; i++) if (_byKind[i] == null) _byKind[i] = ExplosionProfile.CreateDefault((ExplosionKind)i);
            _layers = new FxLayers(_root, materials);
            _fx = new ExplosionFx(_layers);
            _lights = new BlastLights(_root);
            _fires = new GroundFires(_root, _fx, scorchBox, scorchMaterial, maxFires);
        }

        /// <summary>Moves lights, fires and delayed fireballs on. Particles move by themselves in Play mode.</summary>
        public void Step(float dt)
        {
            _time += dt;
            for (int i = _pendingCount - 1; i >= 0; i--)
            {
                if (_pending[i].At > _time) continue;
                Pending p = _pending[i];
                _pending[i] = _pending[--_pendingCount];
                _fx.Fireball(p.Profile, p.Position, p.Normal, p.Velocity, false);
            }
            _lights.Step(dt);
            _fires.Step(dt);
        }

        /// <summary>Step for pictures outside Play mode.</summary>
        public void StepWithParticles(float dt)
        {
            Step(dt);
            _layers.Simulate(dt);
        }

        // ------------------------------------------------------------------ explosions

        public void ExplodeInAir(ExplosionKind kind, Vector3 position, Vector3 velocity)
        {
            Explode(kind, position, Vector3.zero, velocity);
        }

        /// <summary>Something hit the world: earth, rubble or water, depending on what is there.</summary>
        public void ExplodeOnSurface(in RaycastHit hit, bool wreck)
        {
            bool terrain = hit.collider != null && hit.collider.GetComponent<World.TerrainSurface>() != null;
            Vector3 position = hit.point, normal = hit.normal;
            ExplosionKind kind = BlastRules.Surface(terrain, normal, position.y, waterHeight, wreck);
            if (kind == ExplosionKind.Water)
            {
                position.y = waterHeight; // the ray went on to the river bed
                normal = Vector3.up;
            }
            Explode(kind, position, normal, Vector3.zero);
        }

        public void Explode(ExplosionKind kind, Vector3 position, Vector3 normal, Vector3 velocity)
        {
            if (_fx == null) return;
            ExplosionProfile p = _byKind[(int)kind];
            _fx.Burst(p, position, normal, velocity);
            for (int i = 0; i < p.fireballs; i++)
            {
                if (i < 2) _fx.Fireball(p, position, normal, velocity, i == 0);
                else Delay(p, position, normal, velocity, (i - 1) * UnityEngine.Random.Range(0.04f, 0.09f));
            }
            _lights.Flash(position + normal * (p.fireballSize * 0.35f), velocity * 0.45f, p.flashLight, p.lightRange, p.fireballLife);
            if (p.burnSeconds > 0f) _fires.Ignite(position, normal, p.burnSeconds, p.burnSize, p.scorchSize);
            Exploded?.Invoke(new Blast(kind, position, p.shake, p.loudness, p.rubble));
        }

        private void Delay(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, float seconds)
        {
            if (_pendingCount >= MaxPending) return;
            _pending[_pendingCount++] = new Pending { At = _time + seconds, Profile = p, Position = position + velocity * (seconds * 0.4f), Normal = normal, Velocity = velocity };
        }

        // ------------------------------------------------------------------ continuous effects

        public void WreckFire(Vector3 position, Vector3 velocity, float size)
        {
            _fx?.WreckFire(position, velocity, size);
        }

        public void MissileTrail(Vector3 from, Vector3 to, ref float carry)
        {
            _fx?.MissileTrail(from, to, ref carry);
        }

        public void MissileIgnition(Vector3 position, Vector3 forward, Vector3 velocity)
        {
            if (_fx == null) return;
            _fx.MissileIgnition(position, forward, velocity);
            _lights.Flash(position - forward * 3f, velocity, 900f, 70f, 0.35f);
        }
    }
}
