using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// The mixing desk: overall volume, and how far everything steps back while something important
    /// is playing. JetAudio drives it, all sound components read it. Order of importance: warnings,
    /// explosions, cannon, missiles, then engine and wind.
    /// </summary>
    public static class SoundMix
    {
        private static BlastDuck _duck = new BlastDuck();

        public static float Master { get; set; } = 1f;
        /// <summary>Factor for engine, airflow and other background sounds.</summary>
        public static float Background => _duck.Background;
        /// <summary>Factor for the own weapons: they step back less, so the player still hears them.</summary>
        public static float Weapons => _duck.Weapons;
        /// <summary>Dull hearing after a close blast, 0..1.</summary>
        public static float Dull => _duck.Dull;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Master = 1f;
            _duck = new BlastDuck();
        }

        /// <summary>A close explosion whose sound arrives after the delay.</summary>
        public static void Blast(float strength, float delay) => _duck.Add(strength, delay);

        public static void Step(bool cannonFiring, float dt) => _duck.Step(cannonFiring, dt);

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
