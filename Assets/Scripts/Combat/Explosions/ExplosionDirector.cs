using System;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Entry point for everything that blows up, burns or leaves rocket smoke. Picks the profile,
    /// starts everything it consists of and tells sound and camera about the blast.
    /// </summary>
    public sealed class ExplosionDirector : MonoBehaviour
    {
        private const int MaxMarks = 48, MaxSmallFires = 48;

        [Tooltip("One profile per kind of explosion (Assets/Settings/Explosions).")]
        [SerializeField] private ExplosionProfile[] profiles;
        [SerializeField] private FxMaterials materials;
        [SerializeField] private Material scorchMaterial;
        [SerializeField] private Material fireballMaterial;
        [SerializeField] private Mesh scorchBox;
        [Tooltip("Clods, rubble and trunks left lying around an impact.")]
        [SerializeField] private Material rubbleMaterial;
        [Tooltip("Makes all explosions larger or smaller together. 1 = the sizes in the profiles.")]
        [SerializeField, Range(0.25f, 2f)] private float explosionScale = 1f;
        [Tooltip("Most fires burning at the same time. The oldest one dies down for a new one.")]
        [SerializeField, Range(2, 16)] private int maxFires = 8;
        [Tooltip("Height of rivers and sea. Hits below it splash instead of burning.")]
        [SerializeField] private float waterHeight = -1.2f;

        private readonly HotAir _hotAir = new HotAir();
        private readonly SmokeSwirl _swirl = new SmokeSwirl();
        private ExplosionProfile[] _originals, _byKind;
        private float _usedScale;
        private VariantPicker _variants;
        private Transform _root;
        private FxLayers _layers;
        private ExplosionFx _fx;
        private BlastLights _lights;
        private GroundFires _fires, _smallFires;
        private FireVolumes _volumes;
        private const float StreetAboveWater = 1.4f;

        private SmokeTowers _towers;
        private MushroomClouds _mushrooms;
        private BlastWaves _waves;
        private BurnMarks _marks;
        private FireShine _shine;
        private Devastation _devastation;

        public event Action<Blast> Exploded;
        /// <summary>A burning piece came down: place, size in metres, and whether it fell into water.</summary>
        public event Action<Vector3, float, bool> PieceLanded;

        /// <summary>Particles and fireballs.</summary>
        public int ParticleCount => _layers != null ? _layers.ParticleCount + _volumes.Burning : 0;
        public int MarkCount => _marks != null ? _marks.Visible : 0;
        /// <summary>Places the world remembers as devastated.</summary>
        public int DamageCount => _devastation != null ? _devastation.Count : 0;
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
            _waves?.Clear();
            _shine?.Clear();
            _devastation?.Release();
            _devastation = null;
            _layers?.Dispose();
            if (_byKind != null) foreach (ExplosionProfile p in _byKind) Discard(p);
            _byKind = null;
        }

        private void Update()
        {
            Step(Time.deltaTime);
            _devastation.Rubble.Draw();
        }

        /// <summary>Creates all objects up front. Called by Awake, and by tools outside Play mode.</summary>
        public void Setup()
        {
            if (_root != null) return;
            _root = new GameObject("Effects").transform;
            _root.SetParent(transform, false);
            _originals = new ExplosionProfile[Enum.GetValues(typeof(ExplosionKind)).Length];
            if (profiles != null)
            {
                foreach (ExplosionProfile profile in profiles) if (profile != null) _originals[(int)profile.kind] = profile;
            }
            for (int i = 0; i < _originals.Length; i++) if (_originals[i] == null) _originals[i] = ExplosionProfile.CreateDefault((ExplosionKind)i);
            _variants = new VariantPicker(_originals.Length, new System.Random(UnityEngine.Random.Range(0, int.MaxValue)));
            ApplyScale();

            _shine = new FireShine();
            _shine.Clear();
            _layers = new FxLayers(_root, materials);
            _volumes = new FireVolumes(_root, scorchBox, fireballMaterial, (int)FxLayer.FireB);
            _fx = new ExplosionFx(_layers, _volumes);
            _lights = new BlastLights(_root, _shine);
            _waves = new BlastWaves();
            _towers = new SmokeTowers(_fx);
            _mushrooms = new MushroomClouds(_fx);
            _fires = new GroundFires(_root, _fx, maxFires, false, _shine);
            _smallFires = new GroundFires(_root, _fx, MaxSmallFires, true, _shine);
            _marks = new BurnMarks(_root, scorchBox, scorchMaterial, MaxMarks);
            _devastation = new Devastation(_root, rubbleMaterial);
            _devastation.Craters.Opened += (centre, radius) =>
            {
                _fires.Settle(_devastation.Craters);
                _smallFires.Settle(_devastation.Craters);
            };
            _devastation.Rubble.Landed += (place, size) => _fx.DustPuff(place, size);
        }

        /// <summary>Works on copies, so the assets keep their values.</summary>
        private void ApplyScale()
        {
            _usedScale = explosionScale;
            if (_byKind == null) _byKind = new ExplosionProfile[_originals.Length];
            for (int i = 0; i < _byKind.Length; i++)
            {
                Discard(_byKind[i]);
                _byKind[i] = _originals[i].Scaled(explosionScale);
            }
        }

        private static void Discard(ExplosionProfile profile)
        {
            if (profile == null) return;
            if (Application.isPlaying) Destroy(profile);
            else DestroyImmediate(profile);
        }

#if UNITY_EDITOR
        /// <summary>Takes over values changed in the Inspector during Play mode.</summary>
        private void OnValidate()
        {
            _usedScale = -1f;
        }
#endif

        /// <summary>Moves everything on except the particles, which move by themselves in Play mode.</summary>
        public void Step(float dt)
        {
            _volumes.Step(dt);
            _towers.Step(dt);
            _mushrooms.Step(dt);
            _waves.Step(dt);
            _hotAir.Step(dt);
            _devastation.Step(dt);
            _swirl.Step(dt);
            _layers.Stir(_swirl, dt);
            _shine.Begin();
            _lights.Step(dt);
            _fires.Step(dt);
            _smallFires.Step(dt);
            _shine.Publish();
            _marks.Step(dt);
        }

        /// <summary>Step for pictures outside Play mode.</summary>
        public void StepWithParticles(float dt)
        {
            Step(dt);
            _devastation.Craters.Finish();
            _layers.Simulate(dt);
        }

        /// <summary>The flying lumps as they are now, for pictures outside Play mode. Returns their material.</summary>
        public Material FreezeRubble(Mesh into)
        {
            return _devastation.Rubble.Freeze(into);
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

        /// <summary>An atomic bomb went off. Returns the centre: the ground below, not the roof it hit.</summary>
        public Vector3 Detonate(in RaycastHit hit)
        {
            Vector3 ground = hit.point;
            bool water = hit.point.y < waterHeight;
            foreach (RaycastHit below in Physics.RaycastAll(hit.point + Vector3.up * 2f, Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (below.collider.GetComponent<World.TerrainSurface>() != null) ground = below.point;
            }
            // Below the streets of New York the terrain lies under water.
            ground.y = water ? waterHeight : Mathf.Max(ground.y, waterHeight + StreetAboveWater);
            Explode(ExplosionKind.Atomic, ground, Vector3.up, Vector3.zero);
            return ground;
        }

        public void Explode(ExplosionKind kind, Vector3 position, Vector3 normal, Vector3 velocity)
        {
            if (_fx == null) return;
            if (!Mathf.Approximately(_usedScale, explosionScale)) ApplyScale();
            ExplosionProfile p = _byKind[(int)kind];
            // Simulated fire and smoke, if installed. What is left over comes from the particles.
            ExplosionProfile rest = BlastPainter.Paint?.Invoke(p, position, normal, velocity, _lights, _devastation.Craters);
            if (rest != null) p = rest;
            ExplosionVariant variant = ExplosionVariant.All[_variants.Next((int)kind)];
            bool surface = normal != Vector3.zero, onWater = kind == ExplosionKind.Atomic && position.y <= waterHeight + 0.01f;
            _fx.Burst(p, position, normal, velocity);
            if (rest == null) _fx.Fireballs(p, variant, position, normal, velocity);
            _lights.Flash(position + normal * (p.fireballSize * 0.5f), velocity * 0.45f, p.flashLight, p.lightRange, p.fireballLife * 1.5f);
            _waves.Start(position, p.shockSize);
            _hotAir.Add(position, Mathf.Max(p.smokeSize, p.fireballSize));
            _swirl.Roll(position, p.fireballSize);
            if (surface)
            {
                // Off a wall the tower starts in front of it, on the ground in the crater.
                if (kind == ExplosionKind.Atomic)
                {
                    _mushrooms.Raise(position, p.towerHeight, p.fireballSize, p.smokeLife, p.smokeColor);
                    _devastation.Level(position, p.damageRadius);
                }
                else if (p.towerHeight > 0f) _towers.Raise(position + normal * (p.fireballSize * 0.3f), p.towerHeight, p.smokeLife, p.smokeColor);
                if (onWater)
                {
                    _devastation.InAir(position, p.damageRadius); // burns the banks, but water keeps no crater
                }
                else
                {
                    _marks.Add(position, normal, p.scorchSize, kind == ExplosionKind.Building);
                    _devastation.OnSurface(position, normal, p.damageRadius, kind == ExplosionKind.Building);
                }
                if (p.burnSeconds > 0f)
                {
                    if (!onWater) _fires.Ignite(position, normal, p.burnSeconds, p.burnSize);
                    Scatter(p, position);
                }
            }
            else
            {
                _devastation.InAir(position, p.damageRadius);
            }
            Exploded?.Invoke(new Blast(kind, position, p.shake, p.loudness, p.rubble, p.fireballSize));
        }

        /// <summary>Small fires all over the devastated area.</summary>
        private void Scatter(ExplosionProfile p, Vector3 position)
        {
            for (int i = 0; i < p.smallFires; i++)
            {
                Vector2 side = UnityEngine.Random.insideUnitCircle.normalized * (p.damageRadius * UnityEngine.Random.Range(0.2f, 1f));
                Vector3 from = position + new Vector3(side.x, p.fireballSize * 0.6f, side.y);
                if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, p.fireballSize * 2f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > waterHeight)
                {
                    _smallFires.Ignite(hit.point, hit.normal, UnityEngine.Random.Range(0.35f, 1f) * p.burnSeconds, p.burnSize * UnityEngine.Random.Range(0.16f, 0.36f));
                }
            }
        }

        /// <summary>A small burning piece comes down: a puff of dust, a mark and a little fire, no explosion.</summary>
        public void LandPiece(in RaycastHit hit, float size)
        {
            if (_fx == null) return;
            bool water = hit.point.y < waterHeight;
            Vector3 position = water ? new Vector3(hit.point.x, waterHeight, hit.point.z) : hit.point;
            _fx.PieceImpact(position, water ? Vector3.up : hit.normal, size, water);
            PieceLanded?.Invoke(position, size, water);
            if (water) return;
            _marks.Add(position, hit.normal, size * 5f, false);
            _smallFires.Ignite(position, hit.normal, UnityEngine.Random.Range(22f, 45f), size);
        }

        /// <summary>How torn and hot the air is at a place, 0..1.</summary>
        public float TrembleAt(Vector3 position)
        {
            return _hotAir.At(position);
        }

        public void SparksAhead(Vector3 position, Vector3 forward, Vector3 away, float amount)
        {
            _fx?.SparksAhead(position, forward, away, amount);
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
            _lights.Flash(position - forward * 3f, velocity, 2500f, 90f, 0.35f);
        }
    }
}
