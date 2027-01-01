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
        [Tooltip("How far from the centre the other fires start (metres).")]
        [Min(0f)] public float spread = 14f;

        [Header("Fragments")]
        [Range(0, 300)] public int sparks = 40;
        [Tooltip("Glowing drops that fall and draw a line.")]
        [Range(0, 120)] public int drops = 30;
        [Tooltip("Burning pieces with a smoke line.")]
        [Range(0, 30)] public int debris = 10;
        [Tooltip("Largest piece (metres). Most are much smaller.")]
        [Min(0f)] public float debrisSize = 4f;
        [Min(0f)] public float fragmentSpeed = 60f;

        [Header("Smoke")]
        [Min(0f)] public float smokeSize = 49f;
        [Range(0, 30)] public int smokePuffs = 19;
        [Min(0.1f)] public float smokeLife = 22f;
        public Color smokeColor = new Color(0.22f, 0.2f, 0.185f, 0.95f);

        [Tooltip("Height of the smoke tower that climbs out of a hit on the ground. 0 = none.")]
        [Min(0f)] public float towerHeight;

        [Header("Ground")]
        [Tooltip("Puffs of the ring that the pressure wave drives along the ground or the water.")]
        [Range(0, 60)] public int dustRing;
        [Tooltip("Earth, rubble or spray thrown up by the hit.")]
        [Range(0, 40)] public int dust;
        [Min(0f)] public float dustSize = 17f;
        [Min(0f)] public float dustSpeed = 48f;
        public Color dustColor = new Color(0.40f, 0.32f, 0.22f, 0.95f);
        [Tooltip("How long a fire keeps burning here. 0 = no fire.")]
        [Min(0f)] public float burnSeconds;
        [Min(0f)] public float burnSize = 9f;
        [Min(0f)] public float scorchSize;
        [Tooltip("Radius in which trees, ground and houses are devastated. Soot lies half as far again. 0 = none.")]
        [Min(0f)] public float damageRadius;
        [Tooltip("Small fires scattered over the devastated area.")]
        [Range(0, 30)] public int smallFires;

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
                    p.flashSize = 150f; p.flashLight = 25000f; p.lightRange = 600f; p.shockSize = 200f;
                    p.fireballSize = 72f; p.fireballs = 4; p.fireballLife = 1.7f; p.spread = 19f;
                    p.sparks = 110; p.drops = 18; p.debris = 6; p.debrisSize = 2.5f;
                    p.fragmentSpeed = 110f; p.smokeSize = 66f; p.smokePuffs = 14; p.smokeLife = 16f;
                    p.smokeColor = new Color(0.36f, 0.34f, 0.32f, 0.9f); p.loudness = 0.8f; p.rubble = 0f; p.shake = 0.75f; p.damageRadius = 40f;
                    break;
                case ExplosionKind.DroneKill:
                    p.flashSize = 300f; p.flashLight = 60000f; p.lightRange = 900f; p.shockSize = 400f;
                    p.fireballSize = 150f; p.fireballs = 7; p.fireballLife = 2.6f; p.spread = 36f;
                    p.sparks = 170; p.drops = 70; p.debris = 20; p.debrisSize = 5f;
                    p.fragmentSpeed = 95f; p.smokeSize = 150f; p.smokePuffs = 30; p.smokeLife = 28f;
                    p.loudness = 1f; p.rubble = 0.25f; p.shake = 1f; p.damageRadius = 85f;
                    break;
                case ExplosionKind.Secondary:
                    p.flashSize = 120f; p.flashLight = 20000f; p.lightRange = 600f; p.shockSize = 170f;
                    p.fireballSize = 70f; p.fireballs = 3; p.fireballLife = 1.7f; p.spread = 18f;
                    p.sparks = 60; p.drops = 26; p.debris = 6; p.debrisSize = 3f;
                    p.fragmentSpeed = 70f; p.smokeSize = 70f; p.smokePuffs = 8; p.smokeLife = 20f;
                    p.loudness = 0.6f; p.rubble = 0f; p.shake = 0.6f; p.damageRadius = 35f;
                    break;
                case ExplosionKind.Ground:
                    p.flashSize = 170f; p.flashLight = 30000f; p.lightRange = 700f; p.shockSize = 250f;
                    p.fireballSize = 95f; p.fireballs = 6; p.fireballLife = 2f; p.spread = 27f;
                    p.sparks = 90; p.drops = 26; p.debris = 18; p.debrisSize = 4f;
                    p.fragmentSpeed = 65f; p.smokeSize = 75f; p.smokePuffs = 12; p.smokeLife = 24f;
                    p.towerHeight = 200f; p.dustRing = 56; p.dust = 34; p.dustSize = 34f;
                    p.dustSpeed = 88f; p.burnSeconds = 75f; p.burnSize = 21f; p.scorchSize = 80f; p.damageRadius = 62f; p.smallFires = 12;
                    p.loudness = 0.95f; p.rubble = 0.8f; p.shake = 0.9f;
                    break;
                case ExplosionKind.Building:
                    p.flashSize = 160f; p.flashLight = 30000f; p.lightRange = 700f; p.shockSize = 250f;
                    p.fireballSize = 92f; p.fireballs = 5; p.fireballLife = 1.8f; p.spread = 24f;
                    p.sparks = 110; p.drops = 16; p.debris = 28; p.debrisSize = 4.5f;
                    p.fragmentSpeed = 52f; p.smokeSize = 70f; p.smokePuffs = 12; p.smokeLife = 24f;
                    p.smokeColor = new Color(0.28f, 0.26f, 0.24f, 0.95f); p.towerHeight = 200f; p.dustRing = 0; p.dust = 40;
                    p.dustSize = 46f; p.dustSpeed = 62f; p.dustColor = new Color(0.74f, 0.71f, 0.66f, 0.95f); p.burnSeconds = 80f;
                    p.burnSize = 17f; p.scorchSize = 56f; p.damageRadius = 78f; p.smallFires = 11; p.loudness = 0.95f; p.rubble = 1f;
                    p.shake = 0.85f;
                    break;
                case ExplosionKind.WreckCrash:
                    p.flashSize = 300f; p.flashLight = 55000f; p.lightRange = 900f; p.shockSize = 400f;
                    p.fireballSize = 150f; p.fireballs = 9; p.fireballLife = 2.8f; p.spread = 42f;
                    p.sparks = 150; p.drops = 70; p.debris = 26; p.debrisSize = 6f;
                    p.fragmentSpeed = 80f; p.smokeSize = 130f; p.smokePuffs = 20; p.smokeLife = 28f;
                    p.towerHeight = 400f; p.dustRing = 60; p.dust = 34; p.dustSize = 48f;
                    p.dustSpeed = 95f; p.burnSeconds = 120f; p.burnSize = 36f; p.scorchSize = 130f; p.damageRadius = 95f; p.smallFires = 20;
                    p.loudness = 1f; p.rubble = 0.9f; p.shake = 1f;
                    break;
                case ExplosionKind.PlayerJet:
                    p.flashSize = 300f; p.flashLight = 60000f; p.lightRange = 900f; p.shockSize = 400f;
                    p.fireballSize = 150f; p.fireballs = 7; p.fireballLife = 2.6f; p.spread = 36f;
                    p.sparks = 170; p.drops = 70; p.debris = 24; p.debrisSize = 5f;
                    p.fragmentSpeed = 95f; p.smokeSize = 150f; p.smokePuffs = 30; p.smokeLife = 28f;
                    p.loudness = 1f; p.rubble = 0.5f; p.shake = 1f; p.damageRadius = 85f;
                    break;
                case ExplosionKind.Water:
                    p.flashSize = 90f; p.flashLight = 12000f; p.lightRange = 500f; p.shockSize = 220f;
                    p.fireballSize = 42f; p.fireballs = 2; p.fireballLife = 0.9f; p.spread = 10f;
                    p.sparks = 20; p.drops = 0; p.debris = 8; p.debrisSize = 3f;
                    p.fragmentSpeed = 55f; p.smokeSize = 50f; p.smokePuffs = 8; p.smokeLife = 11f;
                    p.smokeColor = new Color(0.75f, 0.78f, 0.8f, 0.55f); p.dustRing = 56; p.dust = 40; p.dustSize = 34f;
                    p.dustSpeed = 120f; p.dustColor = new Color(0.86f, 0.9f, 0.92f, 0.85f); p.loudness = 0.8f; p.rubble = 0.5f;
                    p.shake = 0.8f;
                    break;
                case ExplosionKind.Atomic:
                    p.flashSize = 1600f; p.flashLight = 900000f; p.lightRange = 3500f; p.shockSize = 1500f;
                    p.fireballSize = 420f; p.fireballs = 7; p.fireballLife = 6.5f; p.spread = 95f;
                    p.sparks = 300; p.drops = 90; p.debris = 30; p.debrisSize = 12f;
                    p.fragmentSpeed = 150f; p.smokeSize = 320f; p.smokePuffs = 20; p.smokeLife = 45f;
                    p.smokeColor = new Color(0.42f, 0.36f, 0.31f, 0.95f); p.towerHeight = 950f; p.dustRing = 60; p.dust = 40; p.dustSize = 130f;
                    p.dustSpeed = 150f; p.dustColor = new Color(0.52f, 0.45f, 0.36f, 0.95f); p.burnSeconds = 240f; p.burnSize = 60f;
                    p.damageRadius = 520f; p.smallFires = 30; p.loudness = 1f; p.rubble = 1f; p.shake = 1f;
                    break;
            }
            return p;
        }

        /// <summary>A copy with every length multiplied. Counts, times and colours stay.</summary>
        public ExplosionProfile Scaled(float scale)
        {
            ExplosionProfile p = Instantiate(this);
            p.flashSize *= scale; p.lightRange *= scale; p.flashLight *= scale * scale; p.shockSize *= scale;
            p.fireballSize *= scale; p.spread *= scale; p.debrisSize *= scale; p.fragmentSpeed *= Mathf.Sqrt(scale);
            p.smokeSize *= scale; p.towerHeight *= scale; p.dustSize *= scale; p.dustSpeed *= Mathf.Sqrt(scale);
            p.burnSize *= scale; p.scorchSize *= scale; p.damageRadius *= scale;
            return p;
        }
    }
}
