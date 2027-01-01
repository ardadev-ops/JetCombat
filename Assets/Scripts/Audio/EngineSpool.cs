using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Turbine speed behind the engine sound. A turbine is heavy: it follows the throttle with a
    /// delay, and that delay is what makes an engine sound big.
    /// </summary>
    public struct EngineSpool
    {
        private const float UpPerSecond = 0.6f;
        private const float DownPerSecond = 0.42f;
        private const float MaxSemitones = 3f;

        /// <summary>0 = idle, 1 = full military power.</summary>
        public float Rpm { get; private set; }

        public void Reset(float rpm)
        {
            Rpm = Mathf.Clamp01(rpm);
        }

        public void Step(float throttle, float dt)
        {
            float target = Mathf.Clamp01(throttle);
            Rpm = Mathf.MoveTowards(Rpm, target, (target > Rpm ? UpPerSecond : DownPerSecond) * dt);
        }

        /// <summary>Loudness of the idle, cruise and full-power recordings. Their power always adds up to one.</summary>
        public Vector3 LayerWeights()
        {
            if (Rpm < 0.5f)
            {
                float a = Rpm * Mathf.PI;
                return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            }
            float b = (Rpm - 0.5f) * Mathf.PI;
            return new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b));
        }

        /// <summary>Playback speed of a layer recorded at the given turbine speed; at most three semitones off.</summary>
        public float LayerPitch(float recordedAt)
        {
            float semitones = Mathf.Clamp((Rpm - recordedAt) * 2f * MaxSemitones, -MaxSemitones, MaxSemitones);
            return Mathf.Pow(2f, semitones / 12f);
        }
    }
}
