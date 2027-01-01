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
        [Min(0f)] public float flashSize = 90f;
        [Tooltip("Brightness of the real light that hits the ground and the jet.")]
        [Min(0f)] public float flashLight = 5000f;
        [Min(1f)] public float lightRange = 260f;
        [Tooltip("Diameter of the ring that bends the picture. 0 = none.")]
        [Min(0f)] public float shockSize = 150f;

        [Header("Fireball")]
        [Min(0f)] public float fireballSize = 34f;
        [Range(0, 12)] public int fireballs = 6;
        [Min(0.1f)] public float fireballLife = 1.5f;
        [Tooltip("How far apart the single fires start (metres).")]
        [Min(0f)] public float spread = 9f;

        [Header("Fragments")]
        [Range(0, 120)] public int sparks = 40;
        [Tooltip("Glowing drops that fall and draw a line.")]
        [Range(0, 80)] public int drops = 30;
        [Range(0, 30)] public int debris = 10;
        [Min(0f)] public float fragmentSpeed = 60f;

        [Header("Smoke")]
        [Min(0f)] public float smokeSize = 34f;
        [Range(0, 30)] public int smokePuffs = 10;
        [Min(0.1f)] public float smokeLife = 22f;
        public Color smokeColor = new Color(0.10f, 0.09f, 0.085f, 0.85f);

        [Header("Ground")]
        [Tooltip("Earth, rubble or spray thrown up by the hit.")]
        [Range(0, 40)] public int dust;
        [Min(0f)] public float dustSize = 12f;
        [Min(0f)] public float dustSpeed = 38f;
        public Color dustColor = new Color(0.36f, 0.27f, 0.18f, 0.8f);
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
                    p.flashSize = 62f; p.flashLight = 3500f; p.shockSize = 120f;
                    p.fireballSize = 21f; p.fireballs = 4; p.fireballLife = 1.0f; p.spread = 5f;
                    p.sparks = 55; p.drops = 12; p.debris = 4; p.fragmentSpeed = 85f;
                    p.smokeSize = 20f; p.smokePuffs = 6; p.smokeLife = 15f; p.smokeColor = new Color(0.30f, 0.29f, 0.28f, 0.75f);
                    p.loudness = 0.8f; p.rubble = 0f; p.shake = 0.65f;
                    break;
                case ExplosionKind.DroneKill:
                    p.flashSize = 120f; p.flashLight = 7000f; p.lightRange = 320f; p.shockSize = 210f;
                    p.fireballSize = 40f; p.fireballs = 8; p.fireballLife = 1.7f; p.spread = 13f;
                    p.sparks = 60; p.drops = 46; p.debris = 16; p.fragmentSpeed = 70f;
                    p.smokeSize = 44f; p.smokePuffs = 13; p.smokeLife = 26f;
                    p.loudness = 1f; p.rubble = 0.25f; p.shake = 1f;
                    break;
                case ExplosionKind.Secondary:
                    p.flashSize = 52f; p.flashLight = 3000f; p.shockSize = 0f;
                    p.fireballSize = 25f; p.fireballs = 3; p.fireballLife = 1.2f; p.spread = 6f;
                    p.sparks = 24; p.drops = 26; p.debris = 6; p.fragmentSpeed = 50f;
                    p.smokeSize = 24f; p.smokePuffs = 4; p.smokeLife = 17f;
                    p.loudness = 0.6f; p.rubble = 0f; p.shake = 0.5f;
                    break;
                case ExplosionKind.Ground:
                    p.flashSize = 70f; p.shockSize = 130f;
                    p.fireballSize = 25f; p.fireballs = 4; p.fireballLife = 1.1f; p.spread = 6f;
                    p.sparks = 34; p.drops = 14; p.debris = 14; p.fragmentSpeed = 48f;
                    p.smokeSize = 26f; p.smokePuffs = 6; p.smokeLife = 20f;
                    p.dust = 24; p.dustSize = 15f; p.dustSpeed = 52f;
                    p.burnSeconds = 35f; p.burnSize = 7f; p.scorchSize = 30f;
                    p.loudness = 0.95f; p.rubble = 0.8f; p.shake = 0.85f;
                    break;
                case ExplosionKind.Building:
                    p.flashSize = 64f; p.shockSize = 110f;
                    p.fireballSize = 21f; p.fireballs = 4; p.fireballLife = 1.0f; p.spread = 6f;
                    p.sparks = 46; p.drops = 8; p.debris = 24; p.fragmentSpeed = 40f;
                    p.smokeSize = 24f; p.smokePuffs = 5; p.smokeLife = 20f; p.smokeColor = new Color(0.2f, 0.19f, 0.18f, 0.8f);
                    p.dust = 24; p.dustSize = 19f; p.dustSpeed = 26f; p.dustColor = new Color(0.66f, 0.63f, 0.58f, 0.8f);
                    p.burnSeconds = 35f; p.burnSize = 6f; p.scorchSize = 20f;
                    p.loudness = 0.95f; p.rubble = 1f; p.shake = 0.8f;
                    break;
                case ExplosionKind.WreckCrash:
                    p.flashSize = 105f; p.flashLight = 6000f; p.lightRange = 300f; p.shockSize = 170f;
                    p.fireballSize = 40f; p.fireballs = 8; p.fireballLife = 2.1f; p.spread = 13f;
                    p.sparks = 40; p.drops = 44; p.debris = 20; p.fragmentSpeed = 56f;
                    p.smokeSize = 38f; p.smokePuffs = 9; p.smokeLife = 26f;
                    p.dust = 18; p.dustSize = 18f; p.dustSpeed = 44f;
                    p.burnSeconds = 60f; p.burnSize = 12f; p.scorchSize = 46f;
                    p.loudness = 1f; p.rubble = 0.9f; p.shake = 1f;
                    break;
                case ExplosionKind.PlayerJet:
                    p.flashSize = 105f; p.flashLight = 6000f; p.shockSize = 190f;
                    p.fireballSize = 34f; p.fireballs = 8; p.fireballLife = 1.7f; p.spread = 10f;
                    p.sparks = 60; p.drops = 50; p.debris = 20; p.fragmentSpeed = 60f;
                    p.smokeSize = 36f; p.smokePuffs = 10; p.smokeLife = 22f;
                    p.loudness = 1f; p.rubble = 0.5f; p.shake = 1f;
                    break;
                case ExplosionKind.Water:
                    p.flashSize = 40f; p.flashLight = 2000f; p.shockSize = 90f;
                    p.fireballSize = 14f; p.fireballs = 2; p.fireballLife = 0.6f; p.spread = 3f;
                    p.sparks = 0; p.drops = 0; p.debris = 6; p.fragmentSpeed = 40f;
                    p.smokeSize = 20f; p.smokePuffs = 3; p.smokeLife = 9f; p.smokeColor = new Color(0.75f, 0.78f, 0.8f, 0.5f);
                    p.dust = 30; p.dustSize = 12f; p.dustSpeed = 62f; p.dustColor = new Color(0.86f, 0.9f, 0.92f, 0.85f);
                    p.loudness = 0.8f; p.rubble = 0.5f; p.shake = 0.7f;
                    break;
            }
            return p;
        }
    }
}
