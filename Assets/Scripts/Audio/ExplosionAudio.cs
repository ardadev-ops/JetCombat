using JetWars.Combat;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Sound of explosions: own recordings for near, middle and far that fade into each other, plus deep
    /// pressure and falling debris. Own voices, so gunfire never cuts a blast off.
    /// </summary>
    public sealed class ExplosionAudio : MonoBehaviour
    {
        [SerializeField] private ExplosionDirector explosions;
        [SerializeField] private AudioBank bank;
        [SerializeField] private EnvironmentEcho echo;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [Tooltip("Deep pressure of close explosions.")]
        [SerializeField, Range(0f, 1.5f)] private float pressure = 1f;
        [Tooltip("How strongly close explosions push everything else away and dull the hearing.")]
        [SerializeField, Range(0f, 1.5f)] private float shock = 1f;
        [SerializeField, Range(8, 32)] private int voices = 22;

        private VoicePool _voices;
        private ClipPicker _near, _mid, _far, _debris;
        private AudioListener _listener;
        private float _recent;

        private void Awake()
        {
            _voices = new VoicePool(transform, "Blast", voices, 20, 0.45f);
        }

        private void OnEnable()
        {
            if (explosions != null) explosions.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            if (explosions != null) explosions.Exploded -= OnExploded;
        }

        private void Update()
        {
            _recent = Mathf.MoveTowards(_recent, 0f, Time.deltaTime * 1.6f);
        }

        private void OnExploded(Blast blast)
        {
            if (bank == null) return;
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            float distance = _listener != null ? Vector3.Distance(_listener.transform.position, blast.Position) : 0f;
            float delay = BlastRules.SoundDelay(distance);
            BlastLayers mix = BlastRules.Sound(blast.Loudness, blast.Rubble, distance);
            float gain = SoundMix.Master * volume * BlastRules.Crowding(_recent);
            _recent += blast.Loudness;
            // Big ones are deeper, and no two are alike.
            float pitch = Random.Range(0.92f, 1.08f) * Mathf.Lerp(1.15f, 0.88f, blast.Loudness);

            _voices.Play(_near.Next(bank.blastsNear), blast.Position, mix.Near * gain, pitch, delay);
            _voices.Play(_mid.Next(bank.blastsMid), blast.Position, mix.Mid * gain, pitch, delay);
            _voices.Play(_far.Next(bank.blastsFar), blast.Position, mix.Far * gain, pitch, delay);
            _voices.Play(bank.blastSub, blast.Position, mix.Pressure * gain * pressure, pitch, delay);
            _voices.Play(_debris.Next(bank.debris), blast.Position, mix.Debris * gain, Random.Range(0.85f, 1.15f), delay + Random.Range(0.3f, 0.6f));

            if (echo != null) echo.Answer(0.55f * gain * (mix.Near + mix.Mid), delay, pitch * 0.8f);
            SoundMix.Blast(shock * BlastRules.Deafening(blast.Loudness, distance), delay);
        }
    }
}
