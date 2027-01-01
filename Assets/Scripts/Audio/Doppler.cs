using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Pitch change of a moving sound for a moving listener. Unity derives speeds from position
    /// changes, which spikes at every respawn; here the real flight speeds go in.
    /// </summary>
    public static class Doppler
    {
        public const float SpeedOfSound = 340f;
        private const float MinPitch = 0.5f;
        private const float MaxPitch = 2f;

        public static float Pitch(Vector3 source, Vector3 sourceVelocity, Vector3 listener, Vector3 listenerVelocity)
        {
            Vector3 toListener = listener - source;
            float distance = toListener.magnitude;
            if (distance < 0.01f) return 1f;
            toListener /= distance;

            float heard = SpeedOfSound - Vector3.Dot(listenerVelocity, toListener);
            float emitted = SpeedOfSound - Vector3.Dot(sourceVelocity, toListener);
            // Flying away faster than sound: nothing would catch up, so the lowest pitch stands in.
            if (heard <= 0f) return MinPitch;
            // Approaching at the speed of sound or more: the formula has no finite answer any more.
            if (emitted <= 0f) return MaxPitch;
            return Mathf.Clamp(heard / emitted, MinPitch, MaxPitch);
        }
    }
}
