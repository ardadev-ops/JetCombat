using System.Collections.Generic;
using JetWars.Combat;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Engines of the closest drones, heard from where they are, with Doppler shift. A few sources
    /// are handed to whichever drones are near, so the cost does not grow with their number.
    /// </summary>
    public sealed class FlybyAudio : MonoBehaviour
    {
        [SerializeField] private AudioBank bank;
        [SerializeField, Range(0f, 1f)] private float volume = 0.9f;
        [Tooltip("Distance at which a drone is down to half its volume (m).")]
        [SerializeField, Min(1f)] private float halfDistance = 110f;
        [SerializeField, Min(10f)] private float maxDistance = 1100f;

        private const int Voices = 4;

        private readonly AudioSource[] _sources = new AudioSource[Voices];
        private readonly PracticeTarget[] _drones = new PracticeTarget[Voices];
        private JetHealth _player;
        private Transform _listener;

        private void Awake()
        {
            if (bank == null || bank.droneEngine == null) { enabled = false; return; }
            for (int i = 0; i < Voices; i++)
            {
                _sources[i] = SoundMix.CreateLoop(transform, "Flyby_" + i, bank.droneEngine, 0.9f);
                // Identical loops in step would sound like one.
                _sources[i].time = bank.droneEngine.length * i / Voices;
            }
        }

        private void Start()
        {
            _player = FindFirstObjectByType<JetHealth>();
            AudioListener listener = FindFirstObjectByType<AudioListener>();
            if (listener != null) _listener = listener.transform;
        }

        /// <summary>After the drones and the camera have moved.</summary>
        private void LateUpdate()
        {
            if (_listener == null) return;
            Vector3 ear = _listener.position;
            Vector3 earVelocity = _player != null ? _player.Velocity : Vector3.zero;

            for (int i = 0; i < Voices; i++)
            {
                AudioSource source = _sources[i];
                PracticeTarget drone = _drones[i];
                float target = 0f;
                if (drone != null && drone.IsAlive)
                {
                    Vector3 position = drone.transform.position;
                    float distance = Vector3.Distance(position, ear);
                    target = Loudness(distance);
                    source.transform.position = position;
                    float own = 0.92f + 0.16f * Mathf.Repeat(i * 0.37f, 1f);
                    source.pitch = own * Doppler.Pitch(position, drone.Velocity, ear, earVelocity);
                }
                source.volume = Mathf.MoveTowards(source.volume, target * volume * SoundMix.Master * SoundMix.Background, Time.deltaTime * 6f);
                // Only a silent source may change drones, otherwise the sound would jump.
                if (target <= 0f && source.volume <= 0f) _drones[i] = FindNearest(ear);
            }
        }

        private float Loudness(float distance)
        {
            float ratio = distance / halfDistance;
            return Mathf.Clamp01((maxDistance - distance) / (maxDistance * 0.3f)) / (1f + ratio * ratio);
        }

        private PracticeTarget FindNearest(Vector3 ear)
        {
            IReadOnlyList<PracticeTarget> all = PracticeTarget.All;
            PracticeTarget best = null;
            float bestDistance = maxDistance * maxDistance;
            for (int i = 0; i < all.Count; i++)
            {
                PracticeTarget drone = all[i];
                if (drone == null || !drone.IsAlive || System.Array.IndexOf(_drones, drone) >= 0) continue;
                float distance = (drone.transform.position - ear).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = drone;
            }
            return best;
        }
    }
}
