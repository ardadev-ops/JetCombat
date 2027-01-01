using UnityEngine;
using Random = UnityEngine.Random;

namespace JetWars.Combat
{
    /// <summary>What a blast consists of. Sizes: 1 = a cloud about 100 metres wide.</summary>
    public struct BlastOrder
    {
        /// <summary>Middle of the fireball, or its foot on the ground.</summary>
        public Vector3 Position;
        /// <summary>Where flames, earth and the smoke tower start.</summary>
        public Vector3 Foot;
        public Vector3 Velocity;
        public float Size;
        /// <summary>Fireball on the ground, or one that is open on all sides.</summary>
        public bool InAir;
        /// <summary>1 = black smoke, 5 = white steam.</summary>
        public float Paleness;
        /// <summary>Soil, rubble or water thrown up: how much (0..1), its colour and how wide it flies.</summary>
        public float Earth, EarthSize;
        public Color EarthTint;
        /// <summary>Seconds until the fireball has swallowed less than it shows of the earth.</summary>
        public float EarthDelay;
        /// <summary>Flat dust that the pressure wave sweeps outwards: number of puffs, colour.</summary>
        public int Ring;
        public Color RingTint;
        /// <summary>Flames on the ground and how long they burn.</summary>
        public int Fires;
        public float BurnSeconds;
        public bool Tower;
        /// <summary>Share of embers, ash and sparks.</summary>
        public float Embers, Sparks;
    }

    /// <summary>
    /// Explosions put together from baked simulations: fireball that turns into a smoke cloud, earth,
    /// dust, then flames and a smoke tower. Embers and ash fly around it. Several can burn at once.
    /// </summary>
    public sealed class SimulatedBlast : MonoBehaviour
    {
        private const int Cards = 96, Clouds = 56, Blasts = 12, Glows = 4;
        /// <summary>Places in the list of volumes, then in the list of flat pictures.</summary>
        private const int Ball = 0, Flames = 1, Tower = 2, Soil = 3, Air = 4, Dust = 0;

        private sealed class Blast
        {
            public Vector3 Centre, Drift;
            public float Age = float.MaxValue, Size = 1f, Burn;
            public bool InAir;
        }

        [Tooltip("Fire and smoke with real depth. Order: fireball, flames, smoke tower, soil, fireball in the air.")]
        [SerializeField] private VolumeSheet[] volumes;
        [Tooltip("Small puffs for all volumes.")]
        [SerializeField] private TextAsset detail;
        [Tooltip("Flat pictures: dust.")]
        [SerializeField] private SimulationSheet[] sheets;
        [SerializeField] private Material ember;
        [SerializeField] private Material spark;
        [Tooltip("Test scene only: burn marks and light. In the game the ExplosionDirector does both.")]
        [SerializeField] private Material scorch;
        [SerializeField] private Mesh scorchBox;
        [SerializeField] private bool ownLight = true;
        [Tooltip("1 = a cloud about 100 metres wide.")]
        [SerializeField, Range(0.2f, 3f)] private float size = 1f;
        [SerializeField, Range(0f, 120f)] private float burnSeconds = 40f;
        [SerializeField] private Color soilTint = new Color(0.46f, 0.32f, 0.20f);
        [SerializeField] private Color dustTint = new Color(0.50f, 0.39f, 0.28f);
        [SerializeField] private float flashIntensity = 30000f;

        private SimulatedCards _cards;
        private SimulatedVolumes _volumes;
        private ParticleSystem _embers, _ash, _sparks, _clods;
        private readonly Renderer[] _flying = new Renderer[3];
        private Transform _eye;
        private BurnMarks _marks;
        private readonly FireShine _shine = new FireShine();
        private Light _light;
        private readonly Blast[] _blasts = new Blast[Blasts];
        private readonly Vector4[][] _glow = new Vector4[Blasts][];
        private int _last;

        public int CardsPlaying => _cards != null ? _cards.Playing + _volumes.Playing : 0;
        public Color SoilTint => soilTint;
        public Color DustTint => dustTint;

        /// <summary>Blasts whose fireball is still burning.</summary>
        public int Young
        {
            get
            {
                int count = 0;
                foreach (Blast blast in _blasts) if (blast.Age < 4f) count++;
                return count;
            }
        }

        private void Awake()
        {
            for (int i = 0; i < Blasts; i++)
            {
                _blasts[i] = new Blast();
                _glow[i] = new Vector4[Glows];
            }
            _cards = new SimulatedCards(transform, sheets, Cards);
            _volumes = new SimulatedVolumes(transform, volumes, detail, Clouds);
            _clods = CreateFlakes("Clods", 500, 1.1f, 30f, 0.004f, 0f);
            _embers = CreateFlakes("Embers", 900, 0.35f, 4f, 0.036f, 9f);
            _ash = CreateFlakes("Ash", 1400, 0.05f, 1.5f, 0.012f, 3.5f);
            _sparks = CreateSparks();
            _flying[0] = _clods.GetComponent<Renderer>();
            _flying[1] = _embers.GetComponent<Renderer>();
            _flying[2] = _ash.GetComponent<Renderer>();
            if (!ownLight) return;
            if (scorch != null && scorchBox != null) _marks = new BurnMarks(transform, scorchBox, scorch, 12);
            _light = new GameObject("FireLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        private void OnDestroy()
        {
            _cards?.Dispose();
            _volumes?.Dispose();
            if (ownLight) _shine.Clear();
        }

        public void Clear()
        {
            _cards.Clear();
            _volumes.Clear();
            _clods.Clear();
            _embers.Clear();
            _ash.Clear();
            _sparks.Clear();
            foreach (Blast blast in _blasts) blast.Age = float.MaxValue;
        }

        /// <summary>Flames and smoke towers sink to the floor of a crater that has just opened.</summary>
        public void Settle(Craters craters)
        {
            _volumes.Settle(craters);
        }

        /// <summary>A hit on the ground. "earth" = how much soil flies: 1 in a field, 0 on concrete.</summary>
        public void Explode(Vector3 position, float earth)
        {
            Explode(new BlastOrder
            {
                Position = position, Foot = position, Size = size, Earth = earth, EarthSize = 1f, EarthTint = soilTint, EarthDelay = 2.2f, Ring = 16, RingTint = dustTint,
                Fires = burnSeconds > 0f ? 9 : 0, BurnSeconds = burnSeconds, Tower = true, Embers = 1f, Sparks = 1f,
            });
            _marks?.Add(position, Vector3.up, 26f * size, false);
        }

        public void ExplodeInAir(Vector3 position, Vector3 velocity)
        {
            Explode(new BlastOrder { Position = position, Foot = position, Velocity = velocity, Size = size, InAir = true, Embers = 1f, Sparks = 1f });
        }

        public void Explode(in BlastOrder wanted)
        {
            BlastOrder order = wanted;
            if (!FiniteWatch.IsFinite(order.Position) || !FiniteWatch.IsFinite(order.Foot) || !FiniteWatch.IsFinite(order.Size))
            {
                Debug.LogWarning("[JetWars] Explosion ohne gültigen Ort übersprungen: " + order.Position + ", Größe " + order.Size);
                return;
            }
            if (!FiniteWatch.IsFinite(order.Velocity)) order.Velocity = Vector3.zero;
            _last = Oldest();
            Blast blast = _blasts[_last];
            blast.Centre = order.Position;
            blast.Drift = order.InAir ? order.Velocity * 0.45f : Vector3.zero;
            blast.Age = 0f;
            blast.Size = order.Size;
            blast.Burn = order.Fires > 0 ? order.BurnSeconds : 0f;
            blast.InAir = order.InAir && order.Fires == 0;
            if (order.Fires > 0) blast.Centre = order.Foot;

            Fireball(order);
            if (order.Earth > 0f) Throw(order);
            if (order.Ring > 0) RingOfDust(order);
            if (order.Fires > 0) Fires(order);
            if (order.Tower) Smoke(order);
            Particles(order);
        }

        private int Oldest()
        {
            int oldest = 0;
            for (int i = 1; i < Blasts; i++) if (_blasts[i].Age > _blasts[oldest].Age) oldest = i;
            return oldest;
        }

        private CardShow Volume(int sheet, Vector3 foot, float wait, float life, float tearFrom)
        {
            return new CardShow
            {
                Sheet = sheet, Foot = foot, Wait = wait, Life = life, TearFrom = tearFrom, Cover = 1f, Fire = 1f, Tint = Color.white, Blast = _last, Yaw = Random.Range(0f, Mathf.PI * 2f),
            };
        }

        private void Fireball(in BlastOrder order)
        {
            int sheet = order.InAir ? Air : Ball;
            float seconds = volumes[sheet].seconds;
            CardShow show = Volume(sheet, order.Position, 0f, seconds + (order.InAir ? 13f : 9f), seconds * 0.72f);
            if (order.Paleness > 1f) show.Tint = new Color(order.Paleness, order.Paleness, order.Paleness);
            if (order.InAir)
            {
                show.Drift = order.Velocity * 0.45f;
                show.Brake = 1.3f;
                show.Grow = 0.2f;
                // The simulation flies towards its own x axis.
                Vector3 v = order.Velocity;
                if (v.x * v.x + v.z * v.z > 1f) show.Yaw = Mathf.Atan2(-v.z, v.x);
            }
            _volumes.Play(show, order.Size, 0f);
        }

        /// <summary>A wide spray and a smaller one a moment later, each turned at random.</summary>
        private void Throw(in BlastOrder order)
        {
            for (int i = 0; i < 2; i++)
            {
                CardShow show = Volume(Soil, order.Foot + Flat(3f * order.Size), i * 0.05f, volumes[Soil].seconds, volumes[Soil].seconds * 0.3f);
                show.Cover = Mathf.Clamp01(order.Earth) * 0.65f;
                show.Tint = order.EarthTint;
                show.FadeIn = order.EarthDelay; // the fireball swallows it first
                _volumes.Play(show, order.Size * order.EarthSize * (i == 0 ? 1.5f : 1f), 1f);
            }
        }

        /// <summary>The pressure wave sweeps dust off the ground.</summary>
        private void RingOfDust(in BlastOrder order)
        {
            float turn = Random.Range(0f, 360f), s = order.Size;
            for (int i = 0; i < order.Ring; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, turn + (i + Random.Range(-0.35f, 0.35f)) * 360f / order.Ring, 0f) * Vector3.forward;
                CardShow show = new CardShow
                {
                    Sheet = Dust, Foot = order.Foot + dir * (7f * s), Width = sheets[Dust].metres.x * s * Random.Range(0.3f, 0.65f), Mirrored = Random.value < 0.5f,
                    Wait = Random.Range(0.02f, 0.12f), Life = Random.Range(4f, 7.5f), TearFrom = 1.2f, Fire = 1f, Lean = 0.35f, Blast = _last,
                };
                show.Drift = dir * (Random.Range(26f, 44f) * s);
                show.Brake = 1.7f;
                show.Start = Random.Range(0.1f, 0.5f);
                show.Grow = 0.8f;
                show.FadeIn = 0.15f;
                show.Cover = Mathf.Lerp(0.25f, 0.5f, order.Earth);
                show.Tint = order.RingTint;
                show.Below = 0.05f;
                _cards.Play(show);
            }
        }

        private void Fires(in BlastOrder order)
        {
            float s = order.Size;
            for (int i = 0; i < order.Fires; i++)
            {
                // One large fire in the middle, smaller ones thrown around it.
                float scale = i == 0 ? 0.75f : Random.Range(0.14f, 0.42f);
                float life = order.BurnSeconds * (i == 0 ? 1f : Random.Range(0.35f, 0.9f));
                Vector3 place = order.Foot + Flat(i == 0 ? 0f : Random.Range(5f, 24f) * s);
                if (i > 0)
                {
                    if (Physics.Raycast(place + Vector3.up * (30f * s), Vector3.down, out RaycastHit hit, 130f * s, ~0, QueryTriggerInteraction.Ignore)) place = hit.point;
                    else if (order.InAir) continue; // off a wall and nothing below to burn
                }
                CardShow show = Volume(Flames, place, i == 0 ? 1.1f : Random.Range(0.5f, 1.8f), life, life * 0.6f);
                show.Start = Random.Range(0f, volumes[Flames].seconds);
                show.FadeIn = 0.8f;
                show.FadeTop = 1f;
                show.Settles = true;
                _volumes.Play(show, s * scale, 1f);
            }
        }

        private void Smoke(in BlastOrder order)
        {
            float burn = Mathf.Max(8f, order.BurnSeconds);
            CardShow tower = Volume(Tower, order.Foot + new Vector3(0f, 0f, 0.5f), 5f, burn + 24f, burn + 4f);
            tower.FadeIn = 7f;
            tower.Start = Random.Range(0f, volumes[Tower].seconds);
            tower.FadeTop = 1f;
            tower.Grow = 0.3f;
            tower.Settles = true;
            _volumes.Play(tower, order.Size, -2f);
        }

        private static Vector3 Flat(float radius)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        // ------------------------------------------------------------------ embers, ash, sparks

        private void Particles(in BlastOrder order)
        {
            Vector3 position = order.Position, drift = order.InAir ? order.Velocity * 0.45f : Vector3.zero;
            float s = order.Size, up = order.InAir ? 0f : 0.8f;
            for (int i = 0; i < Mathf.RoundToInt(140f * order.Earth * order.Embers); i++)
            {
                Vector3 dir = (Random.onUnitSphere * 0.75f + Vector3.up).normalized;
                Emit(_clods, order.Foot + Flat(3f * s) + Vector3.up, dir * (Random.Range(10f, 42f) * Mathf.Sqrt(s)), Random.Range(0.15f, 0.7f), Random.Range(3f, 7f));
            }
            for (int i = 0; i < Mathf.RoundToInt(130f * order.Sparks); i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * up).normalized;
                Emit(_sparks, position + dir * (4f * s), drift + dir * (Random.Range(30f, 95f) * Mathf.Sqrt(s)), Random.Range(0.10f, 0.32f), Random.Range(0.7f, 2.4f));
            }
            for (int i = 0; i < Mathf.RoundToInt(170f * order.Embers); i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * up).normalized;
                Emit(_embers, position + dir * (Random.Range(4f, 14f) * s), drift + dir * (Random.Range(8f, 34f) * s), Random.Range(0.08f, 0.26f), Random.Range(1.5f, 7f));
            }
            for (int i = 0; i < Mathf.RoundToInt(320f * order.Embers); i++)
            {
                // Ash leaves the cloud late and sinks for a long time.
                Vector3 from = position + drift * 0.7f + Random.insideUnitSphere * (24f * s) + Vector3.up * (order.InAir ? 0f : 34f * s);
                Emit(_ash, from, Random.insideUnitSphere * 7f, Random.Range(0.14f, 0.42f), Random.Range(9f, 20f));
            }
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life)
        {
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size, startLifetime = life, rotation = Random.Range(0f, 360f) };
            system.Emit(p, 1);
        }

        private ParticleSystem CreateFlakes(string title, int most, float gravity, float fall, float dampen, float turbulence)
        {
            ParticleSystem system = CreateSystem(title, most, gravity, ember);
            Slow(system, fall, dampen);
            // Hot air whirls them around.
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = turbulence;
            noise.frequency = 0.09f;
            noise.scrollSpeed = 0.4f;
            noise.octaveCount = 2;
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            bool ash = title == "Ash", earth = title == "Clods";
            Gradient gradient = new Gradient();
            // Red is heat: embers glow for two thirds of their life, ash is cold almost from the start.
            gradient.SetKeys(
                new[] { new GradientColorKey(ash ? new Color(0.25f, 0f, 0f) : Color.red, 0f), new GradientColorKey(ash ? Color.black : new Color(0.4f, 0f, 0f), ash ? 0.15f : 0.4f), new GradientColorKey(Color.black, ash ? 0.3f : 0.85f) },
                new[] { new GradientAlphaKey(ash ? 0f : 1f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.9f, 0.75f), new GradientAlphaKey(0f, 1f) });
            if (earth) gradient.SetKeys(new[] { new GradientColorKey(Color.black, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            return system;
        }

        /// <summary>
        /// Air takes off a share of the speed above "fall" (metres per second). Not done with "drag times
        /// velocity": at the speed of a drone one frame takes off more than there is, and the numbers run away.
        /// </summary>
        private static void Slow(ParticleSystem system, float fall, float dampen)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.separateAxes = false;
            limit.space = ParticleSystemSimulationSpace.World;
            limit.limit = fall;
            limit.dampen = dampen;
            limit.drag = 0f;
        }

        private ParticleSystem CreateSparks()
        {
            ParticleSystem system = CreateSystem("Sparks", 400, 1.2f, spark);
            Slow(system, 25f, 0.02f);
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.5f;
            return system;
        }

        private ParticleSystem CreateSystem(string title, int most, float gravity, Material material)
        {
            GameObject go = new GameObject(title);
            go.transform.SetParent(transform, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = SimulatedVolumes.Nearest + 100;
            system.Play();
            return system;
        }

        // ------------------------------------------------------------------ light

        private void Update()
        {
            if (_eye == null && Camera.main != null) _eye = Camera.main.transform;
            Vector3 eye = _eye != null ? _eye.position : Vector3.zero;
            for (int i = 0; i < Blasts; i++) Glow(_blasts[i], _glow[i]);
            // Embers and ash fly all through the newest cloud: half of it lies in front of them.
            int order = SimulatedVolumes.Order(Vector3.Distance(_blasts[_last].Centre, eye));
            _flying[0].sortingOrder = _flying[1].sortingOrder = _flying[2].sortingOrder = order;
            _cards.Step(Time.deltaTime, eye, _glow);
            _volumes.Step(Time.deltaTime, eye, _glow);
            _marks?.Step(Time.deltaTime);
            if (ownLight) Shine(_blasts[_last]);
            foreach (Blast blast in _blasts) if (blast.Age < 1000f) blast.Age += Time.deltaTime;
        }

        private static float BallOf(Blast blast)
        {
            return Mathf.Exp(-blast.Age * 1.3f);
        }

        /// <summary>The flickering fire on the ground, 0..1.</summary>
        private static float FireOf(Blast blast)
        {
            if (blast.Burn <= 0f || blast.Age > blast.Burn) return 0f;
            float fire = Mathf.SmoothStep(0f, 1f, blast.Age - 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(blast.Burn * 0.6f, blast.Burn, blast.Age)));
            return fire * (0.75f + 0.5f * (Mathf.PerlinNoise(blast.Age * 7f, 0.3f) - 0.25f));
        }

        /// <summary>Firelight that the smoke of this blast catches from below.</summary>
        private static void Glow(Blast blast, Vector4[] glow)
        {
            if (blast.Age > 1000f)
            {
                glow[0] = Vector4.zero;
                return;
            }
            // In the air the light moves along with the cloud and sits in its middle.
            Vector3 low = blast.Centre + (blast.InAir ? blast.Drift * ((1f - Mathf.Exp(-1.3f * blast.Age)) / 1.3f) : Vector3.up * (4f * blast.Size));
            glow[0] = new Vector4(low.x, low.y, low.z, 5f * BallOf(blast) + 2.2f * FireOf(blast));
        }

        /// <summary>A hard flash, the dying glow of the fireball, then the fire on the ground.</summary>
        private void Shine(Blast blast)
        {
            float flash = Mathf.Exp(-blast.Age * 9f), ball = BallOf(blast);
            float strength = flash + ball * 0.35f + FireOf(blast) * 0.05f;
            _light.enabled = strength > 0.002f;
            _light.intensity = flashIntensity * strength * blast.Size;
            _light.range = Mathf.Lerp(90f, 420f, Mathf.Clamp01(flash + ball)) * blast.Size;
            _light.color = Color.Lerp(new Color(1f, 0.45f, 0.15f), new Color(1f, 0.88f, 0.7f), flash);
            _light.transform.position = blast.Centre + Vector3.up * (blast.InAir ? 0f : Mathf.Lerp(5f, 26f, ball) * blast.Size);
            // Houses take the firelight from here, see FireShine.
            _shine.Begin();
            if (_light.enabled) _shine.Add(_light.transform.position, Mathf.Min(70f, _light.intensity * 0.0016f));
            _shine.Publish();
        }
    }
}
