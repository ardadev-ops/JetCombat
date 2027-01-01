using System.Text;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Unity only says "IsFinite(...)" when something sits at an impossible place, not what. This
    /// waits for that message, looks for the object, names it in the Console and clears it if it is a particle system.
    /// </summary>
    public sealed class FiniteWatch : MonoBehaviour
    {
        private const int MostSearches = 6;
        private const float FarAway = 1e7f; // metres; nothing in the game is out there

        private static volatile bool _alarm;
        private ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[2048];
        private int _searches;
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            _alarm = false; // static fields survive Play
            GameObject go = new GameObject("FiniteWatch") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<FiniteWatch>();
        }

        public static bool IsFinite(float x)
        {
            return !float.IsNaN(x) && !float.IsInfinity(x);
        }

        public static bool IsFinite(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }

        private static bool IsSane(Vector3 v)
        {
            return IsFinite(v) && Mathf.Abs(v.x) < FarAway && Mathf.Abs(v.y) < FarAway && Mathf.Abs(v.z) < FarAway;
        }

        private void OnEnable()
        {
            Application.logMessageReceivedThreaded += OnLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceivedThreaded -= OnLog;
        }

        /// <summary>May come from another thread, so it only leaves a note.</summary>
        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning || _alarm) return;
            if (message.Contains("IsFinite") || message.Contains("IsNormalized") || message.Contains("Invalid AABB")) _alarm = true;
        }

        private void LateUpdate()
        {
            if (!_alarm || Time.unscaledTime < _next) return;
            _alarm = false;
            _next = Time.unscaledTime + 1f;
            if (_searches++ < MostSearches) Search();
        }

        private void Search()
        {
            StringBuilder found = new StringBuilder();
            int count = 0;
            foreach (Camera camera in Camera.allCameras)
                if (!IsSane(camera.transform.position) || !IsFinite(camera.transform.forward)) Add(found, ref count, camera.transform, "Kamera " + camera.transform.position);
            foreach (Renderer renderer in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (!renderer.gameObject.scene.IsValid()) continue; // a prefab, not in the game
                if (renderer is ParticleSystemRenderer)
                {
                    ParticleSystem system = renderer.GetComponent<ParticleSystem>();
                    int bad = CountBad(system);
                    if (bad == 0 && Fits(renderer)) continue;
                    Add(found, ref count, renderer.transform, bad + " von " + system.particleCount + " Partikeln, entfernt");
                    system.Clear(false);
                }
                else if (renderer.enabled && !Fits(renderer)) Add(found, ref count, renderer.transform, "Ort " + renderer.transform.position + ", Grenzen " + renderer.bounds);
            }
            Debug.LogWarning(count > 0
                ? "[JetWars] SCHULDIG an den roten IsFinite-Meldungen (" + count + "):\n" + found
                : "[JetWars] Rote IsFinite-Meldung, aber in diesem Moment liegt kein Objekt falsch.");
        }

        private static bool Fits(Renderer renderer)
        {
            Bounds bounds = renderer.bounds;
            return IsSane(bounds.center) && IsSane(bounds.extents) && IsSane(renderer.transform.position) && IsSane(renderer.transform.lossyScale);
        }

        private int CountBad(ParticleSystem system)
        {
            if (system.particleCount > _particles.Length) _particles = new ParticleSystem.Particle[system.particleCount * 2];
            int alive = system.GetParticles(_particles), bad = 0;
            for (int i = 0; i < alive; i++) if (!IsSane(_particles[i].position) || !IsSane(_particles[i].velocity) || !IsFinite(_particles[i].startSize)) bad++;
            return bad;
        }

        private static void Add(StringBuilder text, ref int count, Transform place, string what)
        {
            if (count++ >= 8) return;
            string path = place.name;
            for (Transform up = place.parent; up != null; up = up.parent) path = up.name + "/" + path;
            text.Append(path).Append(": ").AppendLine(what);
        }
    }
}
