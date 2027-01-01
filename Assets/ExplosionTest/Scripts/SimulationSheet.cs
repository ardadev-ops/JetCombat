using System;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>One baked simulation: its material and how its pictures are spread over time.</summary>
    [Serializable]
    public struct SimulationSheet
    {
        public Material material;
        [Min(2)] public int frames;
        [Tooltip("Length of the simulation (seconds).")]
        [Min(0.1f)] public float seconds;
        [Tooltip("1 = evenly spaced pictures. More = most pictures at the start, where everything happens.")]
        [Min(1f)] public float crowding;
        public bool loop;
        [Tooltip("Real size of the picture (metres).")]
        public Vector2 metres;

        /// <summary>Time at which a picture was taken.</summary>
        public float TimeOf(float frame)
        {
            return loop ? seconds * frame / frames : seconds * Mathf.Pow(Mathf.Max(0f, frame + 0.6f) / frames, crowding);
        }

        /// <summary>This picture, the next one, how far between them, and the motion of the next one relative to this one.</summary>
        public Vector4 At(float time)
        {
            if (loop)
            {
                float at = Mathf.Repeat(time / seconds, 1f) * frames;
                int first = Mathf.Min((int)at, frames - 1);
                return new Vector4(first, (first + 1) % frames, at - first, 1f);
            }
            float place = frames * Mathf.Pow(Mathf.Clamp01(time / seconds), 1f / crowding) - 0.6f;
            int frame = Mathf.Clamp(Mathf.FloorToInt(place), 0, frames - 2);
            float from = TimeOf(frame), to = TimeOf(frame + 1), after = TimeOf(frame + 2);
            return new Vector4(frame, frame + 1, Mathf.Clamp01((time - from) / (to - from)), (to - from) / (after - to));
        }
    }
}
