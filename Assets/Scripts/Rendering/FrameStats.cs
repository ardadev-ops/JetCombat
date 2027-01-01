using System;

namespace JetWars.Rendering
{
    /// <summary>Collects frame times without creating garbage and sums them up.</summary>
    public sealed class FrameStats
    {
        private readonly float[] _samples;
        private float _sum;

        public FrameStats(int capacity)
        {
            _samples = new float[Math.Max(1, capacity)];
        }

        public int Count { get; private set; }
        public float Average => Count > 0 ? _sum / Count : 0f;

        public void Clear()
        {
            Count = 0;
            _sum = 0f;
        }

        public void Add(float value)
        {
            if (value <= 0f || Count >= _samples.Length) return;
            _samples[Count++] = value;
            _sum += value;
        }

        /// <summary>The value that the given share of all samples stays below (0.99 = all but the slowest percent).</summary>
        public float Percentile(float share)
        {
            if (Count == 0) return 0f;
            Array.Sort(_samples, 0, Count);
            return _samples[Math.Min(Count - 1, Math.Max(0, (int)(Count * share)))];
        }
    }
}
