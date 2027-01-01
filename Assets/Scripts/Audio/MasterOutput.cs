using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Last stage before the speakers, next to the AudioListener: dull hearing after a close blast, then
    /// the limiter. Warning tones lie below the dull cutoff, so they always get through.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterOutput : MonoBehaviour
    {
        [Tooltip("Loudness before the limiter. Higher is denser and louder, but flattens the punch.")]
        [SerializeField, Range(0.5f, 2f)] private float drive = 1f;
        [Tooltip("Highest level that reaches the speakers (1 = full scale).")]
        [SerializeField, Range(0.3f, 1f)] private float ceiling = 0.89f;
        [Tooltip("How dull hearing gets after a close explosion. 0 switches it off.")]
        [SerializeField, Range(0f, 1f)] private float dullHearing = 1f;

        private const int MaxChannels = 8;
        private const float OpenCutoff = 18000f, DullCutoff = 1900f;

        private readonly float[] _low = new float[MaxChannels], _lower = new float[MaxChannels];
        private volatile PeakLimiter _limiter;
        private volatile float _dull, _drive = 1f;
        private float _heardDull, _heardDrive = 1f;
        private int _sampleRate = 48000;

        private void Awake()
        {
            CreateLimiter(false);
            AudioSettings.OnAudioConfigurationChanged += CreateLimiter;
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= CreateLimiter;
            PeakLimiter limiter = _limiter;
            if (limiter == null || limiter.HighestPeak <= 0f) return;
            Debug.Log($"[JetWars] Ton: Spitze {Decibel(limiter.HighestPeak):0.0} dBFS, stärkste Absenkung {Decibel(limiter.LowestGain):0.0} dB.");
        }

        private void CreateLimiter(bool deviceChanged)
        {
            _sampleRate = AudioSettings.outputSampleRate;
            _limiter = new PeakLimiter(_sampleRate) { Ceiling = ceiling };
        }

        private void Update()
        {
            _dull = SoundMix.Dull * dullHearing;
            _drive = drive;
            PeakLimiter limiter = _limiter;
            if (limiter != null) limiter.Ceiling = ceiling;
        }

        /// <summary>Audio thread: no Unity calls and no new objects in here.</summary>
        private void OnAudioFilterRead(float[] data, int channels)
        {
            PeakLimiter limiter = _limiter;
            if (limiter == null || channels > MaxChannels) return;

            int frames = data.Length / channels;
            float dull = _heardDull, dullStep = (_dull - dull) / frames;
            float gain = _heardDrive, gainStep = (_drive - gain) / frames;
            float cutoff = OpenCutoff * Mathf.Pow(DullCutoff / OpenCutoff, _dull);
            float follow = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / _sampleRate);
            for (int i = 0; i < frames; i++)
            {
                dull += dullStep;
                gain += gainStep;
                float wet = Mathf.Min(1f, dull * 4f);
                for (int c = 0; c < channels; c++)
                {
                    int index = i * channels + c;
                    float dry = data[index] * gain;
                    _low[c] += follow * (dry - _low[c]);
                    _lower[c] += follow * (_low[c] - _lower[c]);
                    data[index] = dry + (_lower[c] - dry) * wet;
                }
            }
            _heardDull = _dull;
            _heardDrive = _drive;
            limiter.Process(data, channels);
        }

        private static float Decibel(float value)
        {
            return 20f * Mathf.Log10(Mathf.Max(value, 0.0001f));
        }
    }
}
