using System;

namespace JetWars.Audio
{
    /// <summary>
    /// Keeps the sum of all sounds below a ceiling. It delays the sound by a few milliseconds and turns
    /// the volume down before a peak arrives, so nothing distorts and the attack stays.
    /// Runs on the audio thread: creates no objects after the constructor.
    /// </summary>
    public sealed class PeakLimiter
    {
        private const int MaxChannels = 8;

        private readonly int _look;
        private readonly float[] _delay;      // the sound waiting for its turn
        private readonly float[] _averaged;   // the last gains, averaged to a smooth ramp
        private readonly float[] _minGain;    // smallest gain within the look-ahead, as a queue
        private readonly long[] _minAt;
        private readonly float _release;
        private int _head, _count;
        private long _frame;
        private double _sum;
        private float _held = 1f;

        public float Ceiling { get; set; } = 0.89f;
        /// <summary>Lowest gain so far; 0.5 means the limiter took off 6 dB.</summary>
        public float LowestGain { get; private set; } = 1f;
        /// <summary>Highest level that left the limiter.</summary>
        public float HighestPeak { get; private set; }

        public PeakLimiter(int sampleRate, float lookSeconds = 0.003f, float releaseSeconds = 0.18f)
        {
            _look = Math.Max(8, (int)(sampleRate * lookSeconds));
            _delay = new float[_look * MaxChannels];
            _averaged = new float[_look];
            _minGain = new float[_look];
            _minAt = new long[_look];
            _release = 1f - (float)Math.Exp(-1.0 / (sampleRate * releaseSeconds));
            for (int i = 0; i < _look; i++) _averaged[i] = 1f;
            _sum = _look;
        }

        /// <param name="data">Interleaved samples, changed in place.</param>
        public void Process(float[] data, int channels)
        {
            if (channels < 1 || channels > MaxChannels) return;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float value = data[i + c];
                    if (float.IsNaN(value) || float.IsInfinity(value)) data[i + c] = value = 0f;
                    peak = Math.Max(peak, Math.Abs(value));
                }

                // Falls at once, recovers slowly, and never rises above what the coming peaks allow.
                float smallest = Smallest(peak > Ceiling ? Ceiling / peak : 1f);
                _held = Math.Min(smallest, _held + (1f - _held) * _release);

                int slot = (int)(_frame % _look);
                _sum += _held - _averaged[slot];
                _averaged[slot] = _held;
                float gain = (float)(_sum / _look);
                if (gain < LowestGain) LowestGain = gain;

                // Oldest waiting frame out, new one in.
                int oldest = (int)((_frame + 1) % _look) * MaxChannels, newest = slot * MaxChannels;
                for (int c = 0; c < channels; c++)
                {
                    _delay[newest + c] = data[i + c];
                    float value = _delay[oldest + c] * gain;
                    data[i + c] = value;
                    HighestPeak = Math.Max(HighestPeak, Math.Abs(value));
                }
                _frame++;
            }
        }

        /// <summary>Minimum of the last gains without searching them all: smaller newcomers push larger ones out.</summary>
        private float Smallest(float gain)
        {
            if (_count > 0 && _minAt[_head] <= _frame - _look)
            {
                _head = (_head + 1) % _look;
                _count--;
            }
            while (_count > 0 && _minGain[(_head + _count - 1) % _look] >= gain) _count--;
            int tail = (_head + _count) % _look;
            _minGain[tail] = gain;
            _minAt[tail] = _frame;
            _count++;
            return _minGain[_head];
        }
    }
}
