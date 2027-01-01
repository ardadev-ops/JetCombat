using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// The mixing desk: overall volume, and how far everything steps back while something important
    /// is playing. JetAudio sets it, all sound components read it.
    /// </summary>
    public static class SoundMix
    {
        public static float Master { get; set; } = 1f;
        /// <summary>Factor for engine, airflow and other background sounds.</summary>
        public static float Background { get; private set; } = 1f;

        /// <summary>Factor for the own cannon: it steps back less, so the player still hears it fire.</summary>
        public static float Weapons { get; private set; } = 1f;

        private static float _blastUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Master = 1f;
            Background = 1f;
            Weapons = 1f;
            _blastUntil = 0f;
        }

        /// <summary>A close explosion pushes the background down for a moment.</summary>
        public static void Blast(float seconds)
        {
            _blastUntil = Mathf.Max(_blastUntil, Time.time + seconds);
        }

        public static void Step(bool cannonFiring, float dt)
        {
            float target = Time.time < _blastUntil ? 0.3f : cannonFiring ? 0.5f : 1f;
            Background = Mathf.MoveTowards(Background, target, dt * (target < Background ? 9f : 1.5f));
            float weapons = Time.time < _blastUntil ? 0.65f : 1f;
            Weapons = Mathf.MoveTowards(Weapons, weapons, dt * (weapons < Weapons ? 9f : 2f));
        }

        /// <summary>A looping source without any distance effect of its own; the caller sets volume and pitch.</summary>
        public static AudioSource CreateLoop(Transform parent, string name, AudioClip clip, float spatialBlend)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = spatialBlend;
            DisableUnityDistance(source);
            if (clip != null) source.Play();
            return source;
        }

        /// <summary>Distance and Doppler are worked out in code; Unity only pans left and right.</summary>
        public static void DisableUnityDistance(AudioSource source)
        {
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 50000f;
            source.maxDistance = 60000f;
        }
    }
}
