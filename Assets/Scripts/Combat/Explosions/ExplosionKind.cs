using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>What blew up. Every kind has its own <see cref="ExplosionProfile"/>.</summary>
    public enum ExplosionKind
    {
        MissileAir,
        DroneKill,
        Secondary,
        Ground,
        Building,
        WreckCrash,
        PlayerJet,
        Water,
    }

    /// <summary>One explosion, told to everyone who reacts to it: sound, camera, gamepad.</summary>
    public readonly struct Blast
    {
        public readonly ExplosionKind Kind;
        public readonly Vector3 Position;
        /// <summary>0..1, how hard it shakes at close range.</summary>
        public readonly float Shake;
        /// <summary>0..1, how loud it is at close range.</summary>
        public readonly float Loudness;
        /// <summary>0..1, share of falling rubble in the sound.</summary>
        public readonly float Rubble;

        public Blast(ExplosionKind kind, Vector3 position, float shake, float loudness, float rubble)
        {
            Kind = kind;
            Position = position;
            Shake = shake;
            Loudness = loudness;
            Rubble = rubble;
        }
    }
}
