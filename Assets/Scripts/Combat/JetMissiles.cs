using System.Collections.Generic;
using JetWars.Audio;
using JetWars.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetMissiles : MonoBehaviour
    {
        [SerializeField] private JetInputReader input;
        [SerializeField] private JetGun gun;
        [Tooltip("Set in the scene by the builder; the prefab cannot point into the scene.")]
        [SerializeField] private ExplosionDirector explosions;
        [SerializeField] private MissileAudio motorSound;
        [Tooltip("The missiles on the jet, in the order of the rails.")]
        [SerializeField] private GameObject[] racks;
        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material flameMaterial;

        [Header("Seeker")]
        [Tooltip("Half angle around the view centre in which the seeker finds drones (degrees).")]
        [SerializeField, Range(3f, 45f)] private float seekerAngle = 17f;
        [SerializeField, Min(100f)] private float seekerRange = 3200f;
        [SerializeField, Min(0f)] private float lockTime = 0.9f;

        [Header("Missile")]
        [SerializeField, Min(0.1f)] private float reloadTime = 5f;
        [SerializeField, Min(0f)] private float damage = 550f;
        [Tooltip("Top speed on top of the jet's speed at launch (m/s).")]
        [SerializeField] private float extraSpeed = 480f;
        [SerializeField] private float acceleration = 300f;
        [Tooltip("Seconds of free fall before the motor lights.")]
        [SerializeField, Min(0f)] private float dropTime = 0.32f;
        [SerializeField, Min(0.1f)] private float burnTime = 3.2f;
        [Tooltip("Fraction of its speed a missile loses per second once the motor is out.")]
        [SerializeField, Min(0f)] private float coastDrag = 0.09f;
        [Tooltip("Highest turn rate (deg/s), reached only at low speed.")]
        [SerializeField] private float turnRate = 85f;
        [Tooltip("Load factor the airframe can pull (g). Limits the turn rate at high speed.")]
        [SerializeField, Min(1f)] private float maxLoadG = 50f;
        [SerializeField] private float proximityRadius = 14f;
        [SerializeField] private float lifeTime = 9f;

        private const int Rails = 6;
        // Three salvos can be in the air or still smoking at once.
        private const int PoolSize = Rails * 3;
        private const float TrailSeconds = 1.4f;
        /// <summary>Where the missiles hang: wing tips, outer and inner pylons, left and right in turn.</summary>
        public static readonly Vector3[] RailPositions =
        {
            new Vector3(-5.84f, -0.24f, -1.85f), new Vector3(5.84f, -0.24f, -1.85f), new Vector3(-3.75f, -0.655f, -1.45f),
            new Vector3(3.75f, -0.655f, -1.45f), new Vector3(-2.55f, -0.60f, -0.70f), new Vector3(2.55f, -0.60f, -0.70f),
        };

        public PracticeTarget Target { get; private set; }
        /// <summary>Seeker progress 0..1; 1 = locked.</summary>
        public float Lock01 { get; private set; }
        public bool IsLocked => Target != null && Lock01 >= 1f;
        public int RailCount => Rails;
        /// <summary>Reload progress of a rail, 1 = ready.</summary>
        public float Reload01(int rail) => Mathf.Clamp01(1f - (_readyAt[rail] - Time.time) / reloadTime);

        private sealed class Missile
        {
            public GameObject Go;
            public GameObject Body;
            public GameObject Exhaust;
            public TrailRenderer Trail;
            public PracticeTarget Target;
            public Vector3 Direction;
            public Vector3 Drift;
            public float SmokeCarry;
            public bool Burning;
            public float Speed;
            public float TopSpeed;
            public float Age;
            public bool Flying;
            public float HideAt;
        }

        private readonly float[] _readyAt = new float[Rails];
        private Missile[] _pool;
        private Transform _container;
        private Rigidbody _rb;
        private Camera _camera;
        private int _nextRail;
        private float _nextBeep;
        private bool _armed = true;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            if (gun == null) gun = GetComponent<JetGun>();
            _rb = GetComponent<Rigidbody>();
            BuildPool();
        }

        private void OnDestroy()
        {
            if (_container != null) Destroy(_container.gameObject);
        }

        /// <summary>Off while the jet is destroyed. Missiles already in the air keep flying.</summary>
        public void SetArmed(bool armed)
        {
            _armed = armed;
            if (armed) return;
            Target = null;
            Lock01 = 0f;
        }

        private void BuildPool()
        {
            _container = new GameObject("Missiles").transform;
            _pool = new Missile[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = new GameObject("Missile_" + i);
                go.transform.SetParent(_container, false);
                GameObject body = new GameObject("Body");
                body.transform.SetParent(go.transform, false);
                AddPart(body.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.34f, 1.7f, 0.34f), Quaternion.Euler(90f, 0f, 0f), bodyMaterial);
                AddPart(body.transform, PrimitiveType.Sphere, new Vector3(0f, 0f, 1.7f), new Vector3(0.34f, 0.34f, 0.9f), Quaternion.identity, bodyMaterial);
                AddPart(body.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -1.35f), new Vector3(1.3f, 0.05f, 0.6f), Quaternion.identity, bodyMaterial);
                AddPart(body.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -1.35f), new Vector3(0.05f, 1.3f, 0.6f), Quaternion.identity, bodyMaterial);
                // Crossed quads read as a flame from every side.
                GameObject exhaust = new GameObject("Exhaust");
                exhaust.transform.SetParent(body.transform, false);
                exhaust.transform.localPosition = new Vector3(0f, 0f, -1.7f);
                AddPart(exhaust.transform, PrimitiveType.Quad, new Vector3(0f, 0f, -1f), new Vector3(3f, 3f, 1f), Quaternion.identity, flameMaterial);
                AddPart(exhaust.transform, PrimitiveType.Quad, new Vector3(0f, 0f, -3f), new Vector3(8f, 1.3f, 1f), Quaternion.Euler(0f, 90f, 0f), flameMaterial);
                AddPart(exhaust.transform, PrimitiveType.Quad, new Vector3(0f, 0f, -3f), new Vector3(8f, 1.3f, 1f), Quaternion.Euler(90f, 90f, 0f), flameMaterial);
                Light glow = exhaust.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.7f, 0.4f);
                glow.range = 45f;
                glow.intensity = 30f;
                glow.shadows = LightShadows.None;

                TrailRenderer trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = smokeMaterial;
                trail.time = TrailSeconds;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1.6f), new Keyframe(1f, 3f));
                Gradient fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.82f, 0.84f, 0.88f), 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = fade;
                trail.minVertexDistance = 6f;
                trail.alignment = LineAlignment.View;
                trail.textureMode = LineTextureMode.Stretch;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = false;
                go.SetActive(false);
                _pool[i] = new Missile { Go = go, Body = body, Exhaust = exhaust, Trail = trail };
            }
        }

        private static void AddPart(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            DestroyImmediate(part.GetComponent<Collider>()); // must not block the raycasts of the first frame
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = rotation;
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void Update()
        {
            if (!_armed) return;
            UpdateSeeker(Time.deltaTime);
            if (input != null && input.ConsumeMissileRequest()) TryLaunch();
        }

        /// <summary>LateUpdate, so the missiles chase positions the drones have already moved to.</summary>
        private void LateUpdate()
        {
            for (int i = 0; racks != null && i < racks.Length && i < Rails; i++)
            {
                bool ready = Time.time >= _readyAt[i];
                if (racks[i] != null && racks[i].activeSelf != ready) racks[i].SetActive(ready);
            }
            for (int i = 0; i < _pool.Length; i++)
            {
                Missile missile = _pool[i];
                if (missile.Flying) Fly(missile, Time.deltaTime);
                else if (missile.Go.activeSelf && Time.time >= missile.HideAt) missile.Go.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ seeker

        private void UpdateSeeker(float dt)
        {
            if (_camera == null) _camera = Camera.main;
            PracticeTarget best = _camera != null ? FindTarget() : null;
            if (best != Target)
            {
                Target = best;
                Lock01 = 0f;
            }
            if (Target == null) return;

            Lock01 = Mathf.Min(1f, Lock01 + dt / Mathf.Max(0.05f, lockTime));
            if (JetAudio.Instance != null && Time.time >= _nextBeep)
            {
                // Slow beeps while searching, one solid tone rhythm when locked.
                _nextBeep = Time.time + (IsLocked ? 0.55f : 0.24f);
                JetAudio.Instance.PlaySeekerTone(IsLocked);
            }
        }

        private PracticeTarget FindTarget()
        {
            Vector3 eye = _camera.transform.position, forward = _camera.transform.forward;
            PracticeTarget best = null;
            float bestScore = seekerAngle;
            IReadOnlyList<PracticeTarget> all = PracticeTarget.All;
            for (int i = 0; i < all.Count; i++)
            {
                PracticeTarget candidate = all[i];
                if (candidate == null || !candidate.IsAlive) continue;
                Vector3 offset = candidate.transform.position - eye;
                if (offset.sqrMagnitude > seekerRange * seekerRange) continue;
                float score = Vector3.Angle(forward, offset);
                if (score > seekerAngle) continue;
                if (candidate == Target) score *= 0.5f; // do not flicker between neighbours
                if (gun != null && candidate == gun.LockedTarget) score *= 0.6f;
                if (score >= bestScore) continue;
                if (Physics.Linecast(eye, candidate.transform.position, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<PracticeTarget>() == null) continue;
                best = candidate;
                bestScore = score;
            }
            return best;
        }

        // ------------------------------------------------------------------ flight

        private void TryLaunch()
        {
            int rail = Time.time >= _readyAt[_nextRail] ? _nextRail : (_nextRail + 1) % Rails;
            if (Time.time < _readyAt[rail]) return;
            Missile missile = null;
            for (int i = 0; i < _pool.Length && missile == null; i++) if (!_pool[i].Go.activeSelf) missile = _pool[i];
            if (missile == null) return;

            _readyAt[rail] = Time.time + reloadTime;
            _nextRail = (rail + 1) % Rails;

            Vector3 position = transform.TransformPoint(RailPositions[rail]);
            float jetSpeed = _rb != null ? _rb.linearVelocity.magnitude : 0f;
            missile.Target = IsLocked ? Target : null;
            missile.Direction = transform.forward;
            missile.Speed = jetSpeed;
            missile.Drift = transform.up * -7f; // pushed off the pylon
            missile.SmokeCarry = 0f;
            missile.Burning = false;
            missile.TopSpeed = jetSpeed + extraSpeed;
            missile.Age = 0f;
            missile.Flying = true;
            missile.Go.transform.SetPositionAndRotation(position, transform.rotation);
            missile.Body.SetActive(true);
            missile.Go.SetActive(true);
            missile.Trail.Clear();
            missile.Trail.emitting = false;
            missile.Exhaust.SetActive(false);
            if (JetAudio.Instance != null) JetAudio.Instance.PlayMissileRelease(position);
        }

        private void Fly(Missile missile, float dt)
        {
            if (dt <= 0f) return;
            missile.Age += dt;
            Vector3 position = missile.Go.transform.position;
            PracticeTarget target = missile.Target;
            if (target != null && !target.IsAlive) target = missile.Target = null;

            UpdateMotor(missile, position, dt);
            float sinceIgnition = missile.Age - dropTime;
            if (target != null && sinceIgnition > 0f)
            {
                // The fins need a moment to bite, so the missile curves in instead of snapping round.
                float rate = MissileGuidance.TurnRateAt(missile.Speed, maxLoadG, turnRate) * Mathf.Clamp01(sinceIgnition / 0.4f);
                Vector3 toTarget = target.transform.position - position;
                if (!MissileGuidance.TrySteer(ref missile.Direction, toTarget, target.Velocity, missile.Speed, rate, dt))
                {
                    missile.Target = target = null; // overshot
                }
            }

            float distance = missile.Speed * dt;
            if (target != null && MissileGuidance.PassesWithin(missile.Direction, distance, target.transform.position - position, proximityRadius))
            {
                HitDrone(missile, target, position + MissileGuidance.ClosestApproach(missile.Direction, distance, target.transform.position - position));
                return;
            }
            if (Physics.Raycast(position, missile.Direction, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                PracticeTarget drone = hit.collider.GetComponentInParent<PracticeTarget>();
                if (drone != null) HitDrone(missile, drone, hit.point);
                else HitWorld(missile, hit);
                return;
            }

            Vector3 next = position + missile.Direction * distance + missile.Drift * dt;
            missile.Go.transform.SetPositionAndRotation(next, Quaternion.LookRotation(missile.Direction));
            if (missile.Burning && explosions != null) explosions.MissileTrail(position, next, ref missile.SmokeCarry);
            if (missile.Age > lifeTime) Retire(missile);
        }

        /// <summary>Free fall, then thrust, then coasting without flame or smoke.</summary>
        private void UpdateMotor(Missile missile, Vector3 position, float dt)
        {
            if (missile.Age < dropTime)
            {
                missile.Drift += Vector3.down * (Ballistics.Gravity * dt);
                return;
            }

            missile.Drift *= Mathf.Exp(-4f * dt);
            bool burning = missile.Age < dropTime + burnTime;
            if (burning != missile.Burning)
            {
                missile.Burning = burning;
                missile.Exhaust.SetActive(burning);
                missile.Trail.emitting = burning;
                if (burning && JetAudio.Instance != null) JetAudio.Instance.PlayMissileIgnition(position);
                if (burning && motorSound != null) motorSound.Ignite(missile.Go.transform);
                if (!burning && motorSound != null) motorSound.Extinguish(missile.Go.transform);
                if (burning && explosions != null) explosions.MissileIgnition(position, missile.Direction, missile.Direction * missile.Speed);
            }

            if (burning)
            {
                missile.Speed = Mathf.MoveTowards(missile.Speed, missile.TopSpeed, acceleration * dt);
                missile.Exhaust.transform.localScale = new Vector3(1f, 1f, Random.Range(0.8f, 1.2f));
            }
            else
            {
                missile.Speed *= Mathf.Exp(-coastDrag * dt);
            }
        }

        private void HitDrone(Missile missile, PracticeTarget target, Vector3 point)
        {
            missile.Go.transform.position = point; // the smoke reaches the explosion
            Vector3 drift = target.Velocity;
            bool destroyed = target.IsAlive && target.TakeHit(damage);
            if (gun != null) gun.RegisterHit(destroyed);
            // A destroyed drone brings its own, larger explosion.
            if (!destroyed && explosions != null) explosions.ExplodeInAir(ExplosionKind.MissileAir, point, drift * 0.5f);
            Retire(missile);
        }

        private void HitWorld(Missile missile, in RaycastHit hit)
        {
            missile.Go.transform.position = hit.point;
            if (explosions != null) explosions.ExplodeOnSurface(hit, false);
            Retire(missile);
        }

        private void Retire(Missile missile)
        {
            if (motorSound != null) motorSound.Extinguish(missile.Go.transform);
            missile.Flying = false;
            missile.Burning = false;
            missile.Target = null;
            missile.Body.SetActive(false);
            missile.Trail.emitting = false;
            missile.HideAt = Time.time + TrailSeconds + 0.1f;
        }
    }
}
