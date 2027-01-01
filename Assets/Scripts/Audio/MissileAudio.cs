using JetWars.Combat;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>The tearing hiss of burning rocket motors. It flies along with the missile and is heard moving away.</summary>
    public sealed class MissileAudio : MonoBehaviour
    {
        [SerializeField] private AudioBank bank;
        [SerializeField] private JetHealth player;
        [SerializeField] private Transform listener;
        [SerializeField, Range(0f, 1f)] private float volume = 0.75f;

        private const int Voices = 4;

        private struct Motor
        {
            public AudioSource Source;
            public AudioLowPassFilter Air;
            public Transform Missile;
            public Vector3 LastPosition;
            public float Power;
        }

        private readonly Motor[] _motors = new Motor[Voices];

        private void Awake()
        {
            if (bank == null || listener == null) { enabled = false; return; }
            for (int i = 0; i < Voices; i++)
            {
                _motors[i].Source = SoundMix.CreateLoop(transform, "Motor_" + i, bank.missileBurn, 0.7f);
                _motors[i].Source.Stop();
                _motors[i].Source.priority = 30;
                _motors[i].Air = _motors[i].Source.gameObject.AddComponent<AudioLowPassFilter>();
            }
        }

        public void Ignite(Transform missile)
        {
            if (!enabled) return;
            int best = 0;
            for (int i = 0; i < Voices; i++) if (_motors[i].Power < _motors[best].Power) best = i;
            _motors[best].Missile = missile;
            _motors[best].LastPosition = missile.position;
            _motors[best].Power = 0.01f;
            _motors[best].Source.time = Random.Range(0f, bank.missileBurn != null ? bank.missileBurn.length * 0.9f : 0f);
            _motors[best].Source.Play();
        }

        /// <summary>Burnt out or gone.</summary>
        public void Extinguish(Transform missile)
        {
            for (int i = 0; i < Voices; i++) if (_motors[i].Missile == missile) _motors[i].Missile = null;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 ear = listener.position, earVelocity = player != null ? player.Velocity : Vector3.zero;
            for (int i = 0; i < Voices; i++)
            {
                ref Motor motor = ref _motors[i];
                if (motor.Power <= 0f) continue;
                bool burning = motor.Missile != null;
                motor.Power = Mathf.MoveTowards(motor.Power, burning ? 1f : 0f, dt * (burning ? 9f : 4f));
                if (motor.Power <= 0f)
                {
                    motor.Source.Stop();
                    continue;
                }
                if (burning)
                {
                    Vector3 position = motor.Missile.position;
                    Vector3 velocity = (position - motor.LastPosition) / dt;
                    motor.LastPosition = position;
                    motor.Source.transform.position = position;
                    motor.Source.pitch = Doppler.Pitch(position, velocity, ear, earVelocity) * 1.25f;
                }
                float distance = Vector3.Distance(motor.LastPosition, ear);
                motor.Air.cutoffFrequency = MixRules.AirCutoff(distance);
                motor.Source.volume = motor.Power * volume * SoundMix.Master * SoundMix.Weapons * MixRules.MotorLoudness(distance);
            }
        }
    }
}
