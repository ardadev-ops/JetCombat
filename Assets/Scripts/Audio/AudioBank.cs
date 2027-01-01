using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>All recorded sounds in one asset, filled by the scene builder. Sources: Assets/Audio/CREDITS.md.</summary>
    public sealed class AudioBank : ScriptableObject
    {
        [Header("Engine")]
        public AudioClip engineIdle;
        public AudioClip engineMid;
        public AudioClip engineHigh;
        public AudioClip afterburner;
        public AudioClip burnerIgnite;
        public AudioClip airflow;

        [Header("Cannon")]
        public AudioClip cannonStart;
        public AudioClip cannonLoop;
        public AudioClip cannonTail;

        [Header("Combat")]
        public AudioClip[] explosions;
        public AudioClip explosionFar;
        public AudioClip bulletPass;
        public AudioClip droneEngine;
    }
}
