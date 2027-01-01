using JetWars.Combat;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Sound of explosions in four layers: sharp crack, deep punch, long roll and falling rubble.
    /// Distance shifts the mix from the crack to the roll. Own voices, so gunfire never cuts a blast off.
    /// </summary>
    public sealed class ExplosionAudio : MonoBehaviour
    {
        [SerializeField] private ExplosionDirector explosions;
        [SerializeField] private AudioBank bank;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [Tooltip("How long engine and wind step back after a close explosion (seconds).")]
        [SerializeField, Range(0f, 2f)] private float duckSeconds = 0.55f;
        [SerializeField, Range(6, 32)] private int voices = 18;

        // Sound reaches the player late, but not as late as in reality: the kill must still feel linked.
        private const float SoundSpeed = 1000f, MaxDelay = 0.6f, DuckDistance = 450f;

        private AudioSource[] _voices;
        private double[] _busyUntil;
        private AudioClip _punch, _rubble;
        private AudioListener _listener;
        private int _lastCrack = -1;
        private float _recent;

        private void Awake()
        {
            _punch = ClipSynth.BlastPunch();
            _rubble = ClipSynth.Rubble();
            _voices = new AudioSource[voices];
            _busyUntil = new double[voices];
            for (int i = 0; i < voices; i++)
            {
                _voices[i] = SoundMix.CreateLoop(transform, "BlastVoice_" + i.ToString("00"), null, 0.45f);
                _voices[i].loop = false;
            }
        }

        private void OnEnable()
        {
            if (explosions != null) explosions.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            if (explosions != null) explosions.Exploded -= OnExploded;
        }

        private void OnDestroy()
        {
            Destroy(_punch);
            Destroy(_rubble);
        }

        private void Update()
        {
            _recent = Mathf.MoveTowards(_recent, 0f, Time.deltaTime * 1.6f);
        }

        private void OnExploded(Blast blast)
        {
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            float distance = _listener != null ? Vector3.Distance(_listener.transform.position, blast.Position) : 0f;
            BlastLayers mix = BlastRules.Sound(blast.Loudness, blast.Rubble, distance);
            float gain = SoundMix.Master * volume * BlastRules.Crowding(_recent);
            _recent += blast.Loudness;
            float delay = Mathf.Min(MaxDelay, distance / SoundSpeed);
            // Big ones are deeper, and no two are alike.
            float pitch = Random.Range(0.9f, 1.1f) * Mathf.Lerp(1.15f, 0.88f, blast.Loudness);

            Play(NextCrack(), blast.Position, mix.Crack * gain, pitch, delay);
            Play(_punch, blast.Position, mix.Punch * gain, pitch, delay);
            Play(bank != null ? bank.explosionFar : null, blast.Position, mix.Rumble * gain, pitch * 0.85f, delay + 0.03f);
            Play(_rubble, blast.Position, mix.Rubble * gain, Random.Range(0.85f, 1.15f), delay + Random.Range(0.25f, 0.5f));
            if (distance < DuckDistance) SoundMix.Blast(duckSeconds * blast.Loudness);
        }

        private AudioClip NextCrack()
        {
            AudioClip[] clips = bank != null ? bank.explosions : null;
            if (clips == null || clips.Length == 0) return null;
            int index = Random.Range(0, clips.Length);
            if (index == _lastCrack) index = (index + 1) % clips.Length;
            _lastCrack = index;
            return clips[index];
        }

        /// <summary>Takes a free voice, or the quietest one if that is quieter than the new sound.</summary>
        private void Play(AudioClip clip, Vector3 position, float loudness, float pitch, float delay)
        {
            if (clip == null || loudness < 0.01f) return;
            double now = AudioSettings.dspTime;
            int best = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_busyUntil[i] <= now)
                {
                    best = i;
                    break;
                }
                if (_voices[i].volume < _voices[best].volume) best = i;
            }
            AudioSource voice = _voices[best];
            if (_busyUntil[best] > now && voice.volume > loudness) return;
            _busyUntil[best] = now + delay + clip.length / pitch;
            voice.transform.position = position;
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(loudness);
            voice.PlayDelayed(delay);
        }
    }
}
