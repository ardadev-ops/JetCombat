using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>All sounds in one asset, filled by the scene build. Sources: docs/AUDIO_LIZENZEN.md.</summary>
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
        public AudioClip[] cannonStarts;
        public AudioClip cannonLoop;
        public AudioClip[] cannonTails;

        [Header("Hits")]
        public AudioClip[] hits;
        public AudioClip[] misses;
        public AudioClip kill;

        [Header("Missiles")]
        public AudioClip missileRelease;
        public AudioClip[] missileIgnitions;
        public AudioClip missileBurn;

        [Header("Enemies")]
        public AudioClip enemyShot;
        public AudioClip[] bulletPasses;
        public AudioClip droneEngine;

        [Header("Explosions")]
        public AudioClip[] blastsNear;
        public AudioClip[] blastsMid;
        public AudioClip[] blastsFar;
        public AudioClip blastSub;
        public AudioClip[] debris;

        [Header("Surroundings")]
        public AudioClip[] echoCity;
        public AudioClip[] echoHills;
    }
}
