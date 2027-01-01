using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// All numbers of one kind of explosion. Sizes are diameters in metres, times in seconds.
    /// The scene builder creates one asset per kind and never overwrites an existing one.
    /// </summary>
    public sealed class ExplosionProfile : ScriptableObject
    {
        public ExplosionKind kind;

        [Header("Flash and pressure")]
        [Min(0f)] public float flashSize = 99f;
        [Tooltip("Brightness of the real light that hits the ground and the jet.")]
        [Min(0f)] public float flashLight = 5000f;
        [Min(1f)] public float lightRange = 260f;
        [Tooltip("Diameter of the ring that bends the picture. 0 = none.")]
        [Min(0f)] public float shockSize = 188f;

        [Header("Fireball")]
        [Min(0f)] public float fireballSize = 49f;
        [Range(0, 12)] public int fireballs = 6;
        [Min(0.1f)] public float fireballLife = 1.5f;
        [Tooltip("How far apart the single fires start (metres).")]
        [Min(0f)] public float spread = 14f;

        [Header("Fragments")]
        [Range(0, 120)] public int sparks = 40;
        [Tooltip("Glowing drops that fall and draw a line.")]
        [Range(0, 80)] public int drops = 30;
        [Range(0, 30)] public int debris = 10;
        [Min(0f)] public float fragmentSpeed = 60f;

        [Header("Smoke")]
        [Min(0f)] public float smokeSize = 49f;
        [Range(0, 30)] public int smokePuffs = 19;
        [Min(0.1f)] public float smokeLife = 22f;
        public Color smokeColor = new Color(0.055f, 0.05f, 0.046f, 0.95f);

        [Header("Ground")]
        [Tooltip("Earth, rubble or spray thrown up by the hit.")]
        [Range(0, 40)] public int dust;
        [Min(0f)] public float dustSize = 17f;
        [Min(0f)] public float dustSpeed = 48f;
        public Color dustColor = new Color(0.17f, 0.12f, 0.075f, 0.95f);
        [Tooltip("How long a fire keeps burning here. 0 = no fire.")]
        [Min(0f)] public float burnSeconds;
        [Min(0f)] public float burnSize = 9f;
        [Min(0f)] public float scorchSize;

        [Header("Sound and shaking")]
        [Range(0f, 1f)] public float loudness = 1f;
        [Range(0f, 1f)] public float rubble = 0.3f;
        [Range(0f, 1f)] public float shake = 0.8f;

        /// <summary>Starting values. Air: round and glowing. Ground: earth upwards. Building: pale dust off the wall.</summary>
        public static ExplosionProfile CreateDefault(ExplosionKind kind)
        {
            ExplosionProfile p = CreateInstance<ExplosionProfile>();
            p.name = "Explosion_" + kind;
            p.kind = kind;
            switch (kind)
            {
                case ExplosionKind.MissileAir:
                    p.flashSize = 68f; p.flashLight = 3500f; p.shockSize = 150f;
                    p.fireballSize = 30f; p.fireballs = 4; p.fireballLife = 1.0f; p.spread = 8f;
                    p.sparks = 55; p.drops = 12; p.debris = 4; p.fragmentSpeed = 85f;
                    p.smokeSize = 29f; p.smokePuffs = 11; p.smokeLife = 15f; p.smokeColor = new Color(0.22f, 0.21f, 0.2f, 0.85f);
                    p.loudness = 0.8f; p.rubble = 0f; p.shake = 0.65f;
                    break;
                case ExplosionKind.DroneKill:
                    p.flashSize = 132f; p.flashLight = 7000f; p.lightRange = 320f; p.shockSize = 262f;
                    p.fireballSize = 58f; p.fireballs = 8; p.fireballLife = 1.7f; p.spread = 20f;
                    p.sparks = 60; p.drops = 46; p.debris = 16; p.fragmentSpeed = 70f;
                    p.smokeSize = 64f; p.smokePuffs = 25; p.smokeLife = 26f;
                    p.loudness = 1f; p.rubble = 0.25f; p.shake = 1f;
                    break;
                case ExplosionKind.Secondary:
                    p.flashSize = 57f; p.flashLight = 3000f; p.shockSize = 0f;
                    p.fireballSize = 36f; p.fireballs = 3; p.fireballLife = 1.2f; p.spread = 9f;
                    p.sparks = 24; p.drops = 26; p.debris = 6; p.fragmentSpeed = 50f;
                    p.smokeSize = 35f; p.smokePuffs = 8; p.smokeLife = 17f;
                    p.loudness = 0.6f; p.rubble = 0f; p.shake = 0.5f;
                    break;
                case ExplosionKind.Ground:
                    p.flashSize = 77f; p.shockSize = 162f;
                    p.fireballSize = 36f; p.fireballs = 4; p.fireballLife = 1.1f; p.spread = 9f;
                    p.sparks = 34; p.drops = 14; p.debris = 14; p.fragmentSpeed = 48f;
                    p.smokeSize = 38f; p.smokePuffs = 11; p.smokeLife = 20f;
                    p.dust = 32; p.dustSize = 21f; p.dustSpeed = 65f;
                    p.burnSeconds = 35f; p.burnSize = 9f; p.scorchSize = 36f;
                    p.loudness = 0.95f; p.rubble = 0.8f; p.shake = 0.85f;
                    break;
                case ExplosionKind.Building:
                    p.flashSize = 70f; p.shockSize = 138f;
                    p.fireballSize = 30f; p.fireballs = 4; p.fireballLife = 1.0f; p.spread = 9f;
                    p.sparks = 46; p.drops = 8; p.debris = 24; p.fragmentSpeed = 40f;
                    p.smokeSize = 35f; p.smokePuffs = 10; p.smokeLife = 20f; p.smokeColor = new Color(0.13f, 0.12f, 0.11f, 0.9f);
                    p.dust = 32; p.dustSize = 34f; p.dustSpeed = 55f; p.dustColor = new Color(0.66f, 0.63f, 0.58f, 0.95f);
                    p.burnSeconds = 35f; p.burnSize = 8f; p.scorchSize = 24f;
                    p.loudness = 0.95f; p.rubble = 1f; p.shake = 0.8f;
                    break;
                case ExplosionKind.WreckCrash:
                    p.flashSize = 116f; p.flashLight = 6000f; p.lightRange = 300f; p.shockSize = 212f;
                    p.fireballSize = 58f; p.fireballs = 8; p.fireballLife = 2.1f; p.spread = 20f;
                    p.sparks = 40; p.drops = 44; p.debris = 20; p.fragmentSpeed = 56f;
                    p.smokeSize = 55f; p.smokePuffs = 17; p.smokeLife = 26f;
                    p.dust = 24; p.dustSize = 25f; p.dustSpeed = 55f;
                    p.burnSeconds = 60f; p.burnSize = 16f; p.scorchSize = 55f;
                    p.loudness = 1f; p.rubble = 0.9f; p.shake = 1f;
                    break;
                case ExplosionKind.PlayerJet:
                    p.flashSize = 116f; p.flashLight = 6000f; p.shockSize = 238f;
                    p.fireballSize = 49f; p.fireballs = 8; p.fireballLife = 1.7f; p.spread = 15f;
                    p.sparks = 60; p.drops = 50; p.debris = 20; p.fragmentSpeed = 60f;
                    p.smokeSize = 52f; p.smokePuffs = 19; p.smokeLife = 22f;
                    p.loudness = 1f; p.rubble = 0.5f; p.shake = 1f;
                    break;
                case ExplosionKind.Water:
                    p.flashSize = 44f; p.flashLight = 2000f; p.shockSize = 112f;
                    p.fireballSize = 20f; p.fireballs = 2; p.fireballLife = 0.6f; p.spread = 4f;
                    p.sparks = 0; p.drops = 0; p.debris = 6; p.fragmentSpeed = 40f;
                    p.smokeSize = 29f; p.smokePuffs = 6; p.smokeLife = 9f; p.smokeColor = new Color(0.75f, 0.78f, 0.8f, 0.5f);
                    p.dust = 40; p.dustSize = 17f; p.dustSpeed = 78f; p.dustColor = new Color(0.86f, 0.9f, 0.92f, 0.85f);
                    p.loudness = 0.8f; p.rubble = 0.5f; p.shake = 0.7f;
                    break;
            }
            return p;
        }
    }
}
