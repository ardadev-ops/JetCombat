using JetWars.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JetWars.Combat
{
    /// <summary>
    /// Brings the simulated explosions into the flight scene. Takes fire and smoke over from the
    /// ExplosionDirector, which keeps flash, light, shock wave, flying pieces, crater, sound and
    /// shaking. Saves work by itself while the frame rate drops. Without ExplosionDirector it does nothing.
    /// </summary>
    [RequireComponent(typeof(SimulatedBlast))]
    public sealed class GameExplosions : MonoBehaviour
    {
        /// <summary>Name of the prefab in a Resources folder, made by JetWars > Install New Explosions.</summary>
        public const string Prefab = "GameExplosion";
        /// <summary>Diameters in metres that the two fireballs reach at size 1.</summary>
        private const float GroundWidth = 95f, AirWidth = 65f;
        private const float Largest = 320f;
        private const float MostCoarse = 2f;
        private static readonly int CoarseId = Shader.PropertyToID("_JwVolumeCoarse");

        [Tooltip("With more young fireballs than this, new ones come without extra flames.")]
        [SerializeField, Range(1, 8)] private int fullQuality = 3;
        [Tooltip("An explosion may stretch a frame by this factor before the smoke gets coarser.")]
        [SerializeField, Range(1f, 3f)] private float allowedSlowdown = 1.5f;
        [Tooltip("Frames shorter than this are never a reason to save (milliseconds).")]
        [SerializeField, Range(4f, 30f)] private float enoughMs = 11f;
        [SerializeField] private Color plasterTint = new Color(1.35f, 1.3f, 1.2f);
        [SerializeField] private Color sprayTint = new Color(2.5f, 2.6f, 2.7f);
        [SerializeField] private Color sprayRingTint = new Color(1.5f, 1.55f, 1.6f);

        private SimulatedBlast _blast;
        private ExplosionProfile[] _rest, _from;
        private Craters _craters;
        private const int MostReports = 40;
        private float _calm = 0.011f, _busy = 0.011f, _coarse, _since = -1f, _slowest;
        private int _frames, _reports;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            Shader.SetGlobalFloat(CoarseId, 0f); // shader globals survive Play
            ExplosionDirector director = FindAnyObjectByType<ExplosionDirector>();
            GameObject prefab = Resources.Load<GameObject>(Prefab);
            if (director == null || prefab == null) return;
            GameObject go = Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(go, director.gameObject.scene);
            go.GetComponent<GameExplosions>().Connect(director);
        }

        private void Connect(ExplosionDirector director)
        {
            _blast = GetComponent<SimulatedBlast>();
            int kinds = System.Enum.GetValues(typeof(ExplosionKind)).Length;
            _rest = new ExplosionProfile[kinds];
            _from = new ExplosionProfile[kinds];
            // Flying pieces, sparks and the flash lie on top of the clouds, old smoke and trails below them.
            foreach (Renderer renderer in director.GetComponentsInChildren<Renderer>(true))
                if (renderer.sortingOrder >= (int)FxLayer.Debris) renderer.sortingOrder += SimulatedVolumes.Nearest + 200;
            BlastPainter.Paint = Paint;
            Debug.Log("[JetWars] New explosions are on.");
        }

        private void OnDestroy()
        {
            if (BlastPainter.Paint == Paint) BlastPainter.Paint = null;
            if (_craters != null) _craters.Opened -= OnCrater;
            Shader.SetGlobalFloat(CoarseId, 0f);
            if (_rest != null) foreach (ExplosionProfile profile in _rest) if (profile != null) Destroy(profile);
        }

        private void OnCrater(Vector3 centre, float radius)
        {
            _blast.Settle(_craters);
        }

        /// <summary>
        /// Only the kinds and sizes the simulations were made for. Any other weapon, however large, keeps its own look.
        /// </summary>
        private static bool Knows(ExplosionProfile p)
        {
            switch (p.kind)
            {
                case ExplosionKind.MissileAir:
                case ExplosionKind.DroneKill:
                case ExplosionKind.Secondary:
                case ExplosionKind.Ground:
                case ExplosionKind.Building:
                case ExplosionKind.WreckCrash:
                case ExplosionKind.PlayerJet:
                case ExplosionKind.Water:
                    return p.fireballSize > 1f && p.fireballSize <= Largest;
                default:
                    return false;
            }
        }

        private ExplosionProfile Paint(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, BlastLights lights, Craters craters)
        {
            if (_craters == null && craters != null)
            {
                _craters = craters;
                _craters.Opened += OnCrater;
            }
            if (!Knows(p)) return null;
            bool crowded = _blast.Young >= fullQuality;
            bool surface = normal != Vector3.zero, water = p.kind == ExplosionKind.Water;
            BlastOrder order = new BlastOrder { Position = position, Foot = position, Velocity = velocity, Embers = crowded ? 0.4f : 1f };
            if (!surface)
            {
                order.InAir = true;
                order.Size = p.fireballSize / AirWidth;
            }
            else if (water) Splash(ref order, p);
            else if (normal.y > 0.55f) Ground(ref order, p, crowded);
            else Wall(ref order, p, normal, crowded);
            _blast.Explode(order);
            if (_since < 0f)
            {
                _since = _slowest = 0f;
                _frames = 0;
            }

            if (surface && order.Fires > 0 && lights != null)
            {
                float s = order.Size;
                lights.Flash(position + normal * (4f * s) + Vector3.up * (4f * s), Vector3.zero, 3400f * s * s, 230f * s, order.BurnSeconds);
            }
            return Rest(p);
        }

        /// <summary>Soil flies out of fields and woods, hardly anything out of streets and roofs.</summary>
        private void Ground(ref BlastOrder order, ExplosionProfile p, bool crowded)
        {
            bool soft = Physics.Raycast(order.Position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponent<TerrainSurface>() != null;
            bool roof = p.kind == ExplosionKind.Building;
            order.Size = p.fireballSize / GroundWidth;
            order.Earth = soft ? 1f : 0.45f;
            order.EarthSize = soft ? 1f : 0.7f;
            order.EarthTint = soft ? _blast.SoilTint : plasterTint * 0.75f;
            order.EarthDelay = 2.2f;
            order.Ring = crowded ? 8 : 16;
            order.RingTint = soft ? _blast.DustTint : plasterTint * 0.6f;
            order.Fires = crowded ? 3 : roof ? 5 : 8;
            order.BurnSeconds = p.burnSeconds;
            order.Tower = p.towerHeight > 0f;
        }

        /// <summary>Off a wall the fire bursts out into the open. Dust of the facade makes its smoke paler.</summary>
        private void Wall(ref BlastOrder order, ExplosionProfile p, Vector3 normal, bool crowded)
        {
            order.InAir = true;
            order.Size = p.fireballSize * 0.9f / AirWidth;
            order.Foot += normal * 2f;
            order.Position += normal * (p.fireballSize * 0.22f);
            order.Velocity = normal * 30f;
            order.Paleness = 2.2f;
            order.Fires = crowded ? 2 : 4;
            order.BurnSeconds = p.burnSeconds;
            order.Tower = p.towerHeight > 0f;
        }

        /// <summary>A white fountain with little fire in it.</summary>
        private void Splash(ref BlastOrder order, ExplosionProfile p)
        {
            order.Size = p.fireballSize / GroundWidth;
            order.Earth = 1f;
            order.EarthSize = 2.3f;
            order.EarthTint = sprayTint;
            order.EarthDelay = 0.25f;
            order.Ring = 16;
            order.RingTint = sprayRingTint;
            order.Embers = 0f;
            order.Paleness = 5f; // steam instead of soot
        }

        /// <summary>What the particles still do: flash, shock, sparks, drops and burning pieces.</summary>
        private ExplosionProfile Rest(ExplosionProfile p)
        {
            int kind = (int)p.kind;
            if (_from[kind] == p && _rest[kind] != null) return _rest[kind];
            if (_rest[kind] != null) Destroy(_rest[kind]);
            ExplosionProfile rest = Instantiate(p);
            rest.smokePuffs = rest.dust = rest.dustRing = 0;
            rest.towerHeight = rest.burnSeconds = 0f;
            _from[kind] = p;
            return _rest[kind] = rest;
        }

        /// <summary>Tells in the Console what the first four seconds of an explosion cost.</summary>
        private void Report(float frame)
        {
            if (_since < 0f) return;
            _since += frame;
            _frames++;
            _slowest = Mathf.Max(_slowest, frame);
            if (_since < 4f) return;
            if (_reports++ < MostReports)
                Debug.Log("[JetWars] Explosion: " + (_frames / _since).ToString("0") + " FPS im Schnitt, vorher " + (1f / _calm).ToString("0") + ", langsamstes Bild "
                    + (_slowest * 1000f).ToString("0") + " ms, Wolken " + _blast.CardsPlaying + ", Bremse " + _coarse.ToString("0.0"));
            _since = -1f;
        }

        /// <summary>Longer steps through the smoke while the frame rate suffers, short ones again once there is room.</summary>
        private void Update()
        {
            float frame = Time.unscaledDeltaTime;
            Report(frame);
            if (frame <= 0f || frame > 0.25f) return;
            float ease = 1f - Mathf.Exp(-frame * 6f);
            if (_blast.CardsPlaying == 0)
            {
                _calm = Mathf.Lerp(_calm, frame, ease * 0.3f);
                _busy = _calm;
                _coarse = 0f;
            }
            else
            {
                _busy = Mathf.Lerp(_busy, frame, ease);
                float limit = Mathf.Max(_calm * allowedSlowdown, enoughMs * 0.001f);
                if (_busy > limit) _coarse += frame * 2f;
                else if (_busy < limit * 0.75f) _coarse -= frame * 0.3f;
                _coarse = Mathf.Clamp(_coarse, 0f, MostCoarse);
            }
            Shader.SetGlobalFloat(CoarseId, _coarse);
        }
    }
}
