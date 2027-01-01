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
        [Tooltip("Pieces of a broken drone hitting the ground.")]
        [SerializeField, Range(0f, 1f)] private float pieceVolume = 0.5f;
        [SerializeField, Range(8, 32)] private int voices = 28;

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
            if (explosions == null) return;
            explosions.Exploded += OnExploded;
            explosions.PieceLanded += OnPieceLanded;
        }

        private void OnDisable()
        {
            if (explosions == null) return;
            explosions.Exploded -= OnExploded;
            explosions.PieceLanded -= OnPieceLanded;
        }

        private void Update()
        {
            _recent = Mathf.MoveTowards(_recent, 0f, Time.deltaTime * 1.6f);
        }

        private void OnExploded(Blast blast)
        {
            if (bank == null) return;
            float distance = DistanceTo(blast.Position);
            float delay = BlastRules.SoundDelay(distance);
            float reach = BlastRules.Reach(blast.FireSize);
            BlastLayers mix = BlastRules.Sound(blast.Loudness, blast.Rubble, distance / reach);
            float gain = SoundMix.Master * volume * BlastRules.Crowding(_recent);
            _recent += BlastRules.Crowd(blast.Loudness);
            // Big ones are deeper, and no two are alike.
            float pitch = Random.Range(0.92f, 1.08f) * Mathf.Lerp(1.15f, 0.88f, blast.Loudness) / Mathf.Pow(reach, 0.2f);

            _voices.Play(_near.Next(bank.blastsNear), blast.Position, mix.Near * gain, pitch, delay);
            _voices.Play(_mid.Next(bank.blastsMid), blast.Position, mix.Mid * gain, pitch, delay);
            _voices.Play(_far.Next(bank.blastsFar), blast.Position, mix.Far * gain, pitch, delay);
            _voices.Play(bank.blastSub, blast.Position, mix.Pressure * gain * pressure, pitch, delay);
            _voices.Play(_debris.Next(bank.debris), blast.Position, mix.Debris * gain, Random.Range(0.85f, 1.15f), delay + Random.Range(0.3f, 0.6f));

            if (echo != null) echo.Answer(0.55f * gain * (mix.Near + mix.Mid), delay, pitch * 0.8f);
            SoundMix.Blast(shock * BlastRules.Deafening(blast.Loudness, distance / reach), delay);
        }

        /// <summary>A short crash of metal and earth, no explosion: it must not be mistaken for the wreck itself.</summary>
        private void OnPieceLanded(Vector3 position, float size, bool water)
        {
            if (bank == null) return;
            float distance = DistanceTo(position);
            float loudness = SoundMix.Master * volume * pieceVolume / (1f + Mathf.Pow(distance / 400f, 1.5f));
            float delay = BlastRules.SoundDelay(distance), pitch = Random.Range(0.85f, 1.15f);
            _voices.Play(_mid.Next(bank.blastsMid), position, loudness * 0.6f, pitch * 1.3f, delay);
            if (!water) _voices.Play(_debris.Next(bank.debris), position, loudness, pitch, delay + 0.05f);
        }

        private float DistanceTo(Vector3 position)
        {
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            return _listener != null ? Vector3.Distance(_listener.transform.position, position) : 0f;
        }
    }
}
