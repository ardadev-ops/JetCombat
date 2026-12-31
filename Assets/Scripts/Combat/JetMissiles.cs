using System.Collections.Generic;
using JetWars.Audio;
using JetWars.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Heat-seeking missiles: keep a drone near the reticle until the seeker has locked, then fire.
    /// Missiles leave a smoke trail, accelerate and turn towards the target's predicted position.
    /// Two rails reload independently. All objects are pooled.
    /// </summary>
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetMissiles : MonoBehaviour
    {
        [SerializeField] private JetInputReader input;
        [SerializeField] private JetGun gun;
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
        [SerializeField, Min(0f)] private float damage = 150f;
        [Tooltip("Top speed on top of the jet's speed at launch (m/s).")]
        [SerializeField] private float extraSpeed = 420f;
        [SerializeField] private float acceleration = 380f;
        [SerializeField] private float turnRate = 85f;
        [SerializeField] private float proximityRadius = 14f;
        [SerializeField] private float lifeTime = 9f;

        private const int Rails = 2;
        private const int PoolSize = 6;
        private const float TrailSeconds = 3.2f;
        private static readonly Vector3[] RailPositions = { new Vector3(-3.4f, -0.9f, 0f), new Vector3(3.4f, -0.9f, 0f) };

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
            public TrailRenderer Trail;
            public PracticeTarget Target;
            public Vector3 Direction;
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
                AddPart(body.transform, PrimitiveType.Quad, new Vector3(0f, 0f, -3f), new Vector3(3.4f, 3.4f, 1f), Quaternion.identity, flameMaterial);
                AddPart(body.transform, PrimitiveType.Quad, new Vector3(0f, 0f, -3.6f), new Vector3(5f, 1.5f, 1f), Quaternion.Euler(0f, 90f, 0f), flameMaterial);

                TrailRenderer trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = smokeMaterial;
                trail.time = TrailSeconds;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.15f, 2.4f), new Keyframe(1f, 6.5f));
                Gradient fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.82f, 0.84f, 0.88f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = fade;
                trail.minVertexDistance = 6f;
                trail.alignment = LineAlignment.View;
                trail.textureMode = LineTextureMode.Stretch;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = false;
                go.SetActive(false);
                _pool[i] = new Missile { Go = go, Body = body, Trail = trail };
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
            missile.Speed = jetSpeed + 25f;
            missile.TopSpeed = jetSpeed + extraSpeed;
            missile.Age = 0f;
            missile.Flying = true;
            missile.Go.transform.SetPositionAndRotation(position, transform.rotation);
            missile.Body.SetActive(true);
            missile.Go.SetActive(true);
            missile.Trail.Clear();
            missile.Trail.emitting = true;
            if (JetAudio.Instance != null) JetAudio.Instance.PlayMissileLaunch(position);
        }

        private void Fly(Missile missile, float dt)
        {
            if (dt <= 0f) return;
            missile.Age += dt;
            Vector3 position = missile.Go.transform.position;
            PracticeTarget target = missile.Target;
            if (target != null && !target.IsAlive) target = missile.Target = null;

            missile.Speed = Mathf.MoveTowards(missile.Speed, missile.TopSpeed, acceleration * dt);
            // Clear the wing before steering.
            if (target != null && missile.Age > 0.2f)
            {
                Vector3 offset = target.transform.position - position;
                float time = offset.magnitude / Mathf.Max(1f, missile.Speed);
                Vector3 lead = offset + target.Velocity * time;
                if (Vector3.Angle(missile.Direction, offset) > 110f) missile.Target = target = null; // overshot
                else missile.Direction = Vector3.RotateTowards(missile.Direction, lead.normalized, turnRate * Mathf.Deg2Rad * dt, 0f).normalized;
            }

            float distance = missile.Speed * dt;
            if (target != null)
            {
                Vector3 offset = target.transform.position - position;
                float along = Mathf.Clamp(Vector3.Dot(offset, missile.Direction), 0f, distance);
                if ((offset - missile.Direction * along).sqrMagnitude < proximityRadius * proximityRadius)
                {
                    Hit(missile, target, target.transform.position);
                    return;
                }
            }
            if (Physics.Raycast(position, missile.Direction, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                Hit(missile, hit.collider.GetComponentInParent<PracticeTarget>(), hit.point);
                return;
            }

            missile.Go.transform.SetPositionAndRotation(position + missile.Direction * distance, Quaternion.LookRotation(missile.Direction));
            if (missile.Age > lifeTime) Retire(missile);
        }

        private void Hit(Missile missile, PracticeTarget target, Vector3 point)
        {
            missile.Go.transform.position = point; // the smoke reaches the explosion
            bool destroyed = target != null && target.IsAlive && target.TakeHit(damage);
            if (target != null && gun != null) gun.RegisterHit(destroyed);
            if (!destroyed)
            {
                if (CombatFx.Instance != null) CombatFx.Instance.PlayExplosion(point, 0.7f);
                if (JetAudio.Instance != null) JetAudio.Instance.PlayExplosion(point);
            }
            Retire(missile);
        }

        private static void Retire(Missile missile)
        {
            missile.Flying = false;
            missile.Target = null;
            missile.Body.SetActive(false);
            missile.Trail.emitting = false;
            missile.HideAt = Time.time + TrailSeconds + 0.1f;
        }
    }
}
