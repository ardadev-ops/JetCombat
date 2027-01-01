using JetWars.Combat;
using JetWars.Flight;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Cockpit warnings: rising tone when the course hits the ground, horn before and during a stall.</summary>
    public sealed class WarningAudio : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetHealth health;
        [SerializeField, Range(0f, 1f)] private float volume = 0.3f;

        private AudioSource _source;
        private AudioClip _pullUp, _stall;

        private void Awake()
        {
            _pullUp = ClipSynth.PullUp();
            _stall = ClipSynth.StallHorn();
            _source = SoundMix.CreateLoop(transform, "Warning", null, 0f);
            _source.loop = false;
            _source.priority = 0; // never dropped, however much is going on
        }

        private void Update()
        {
            if (flight == null || (health != null && !health.IsAlive))
            {
                if (_source.isPlaying) _source.Stop();
                return;
            }
            // A warning always finishes its tone, so a flickering condition does not chop it up.
            if (_source.isPlaying) return;
            AudioClip clip = health != null && health.TerrainAhead ? _pullUp : flight.IsStalling || flight.StallWarning > 0.35f ? _stall : null;
            if (clip == null) return;
            _source.clip = clip;
            _source.volume = volume * SoundMix.Master;
            _source.Play();
        }
    }
}
