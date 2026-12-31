using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Burning wrecks of destroyed drones that tumble down and explode on the ground (pooled).</summary>
    public sealed class FallingWrecks : MonoBehaviour
    {
        private const int PoolSize = 4;
        private const float MaxTime = 14f;
        private const float SmokeInterval = 0.045f;

        public static FallingWrecks Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private sealed class Wreck
        {
            public GameObject Go;
            public Vector3 Velocity;
            public Vector3 Tumble;
            public float Until;
            public float NextSmoke;
        }

        private readonly Wreck[] _pool = new Wreck[PoolSize];
        private int _next;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            // Copies are made up front, so a kill never causes a hitch.
            if (PracticeTarget.All.Count == 0) return;
            Transform source = PracticeTarget.All[0].Visual;
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = Instantiate(source.gameObject, transform);
                go.name = "Wreck_" + i;
                go.transform.localScale = source.lossyScale;
                foreach (TrailRenderer trail in go.GetComponentsInChildren<TrailRenderer>(true)) Destroy(trail);
                foreach (Collider part in go.GetComponentsInChildren<Collider>(true)) Destroy(part);
                go.SetActive(false);
                _pool[i] = new Wreck { Go = go };
            }
        }

        public void Spawn(Transform visual, Vector3 velocity)
        {
            Wreck wreck = _pool[_next];
            _next = (_next + 1) % PoolSize;
            if (wreck == null) return;
            wreck.Go.transform.SetPositionAndRotation(visual.position, visual.rotation);
            wreck.Velocity = velocity * 0.75f + Random.insideUnitSphere * 14f;
            wreck.Tumble = Random.onUnitSphere * Random.Range(120f, 300f);
            wreck.Until = Time.time + MaxTime;
            wreck.NextSmoke = 0f;
            wreck.Go.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PoolSize; i++)
            {
                Wreck wreck = _pool[i];
                if (wreck == null || !wreck.Go.activeSelf) continue;
                Transform t = wreck.Go.transform;

                wreck.Velocity += Vector3.down * (14f * dt);
                Vector3 step = wreck.Velocity * dt;
                if (Physics.Raycast(t.position, step.normalized, out RaycastHit hit, step.magnitude + 1f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<PracticeTarget>() == null)
                {
                    if (CombatFx.Instance != null) CombatFx.Instance.PlayExplosion(hit.point + hit.normal * 2f, 1.3f);
                    if (Audio.JetAudio.Instance != null) Audio.JetAudio.Instance.PlayExplosion(hit.point);
                    wreck.Go.SetActive(false);
                    continue;
                }

                t.position += step;
                t.Rotate(wreck.Tumble * dt, Space.World);
                if (Time.time >= wreck.NextSmoke)
                {
                    wreck.NextSmoke = Time.time + SmokeInterval;
                    if (CombatFx.Instance != null) CombatFx.Instance.PlayWreckSmoke(t.position, wreck.Velocity);
                }
                if (Time.time > wreck.Until || t.position.y < -60f) wreck.Go.SetActive(false);
            }
        }
    }
}
