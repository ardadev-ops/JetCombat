namespace JetWars.Combat
{
    /// <summary>One way the fires of an explosion can be arranged.</summary>
    public readonly struct ExplosionVariant
    {
        /// <summary>Size of the first fire and of the others, as factors.</summary>
        public readonly float Main, Others;
        /// <summary>Stretch of the cloud of fires: sideways along one axis, and upwards.</summary>
        public readonly float Wide, Tall;
        /// <summary>Seconds between the fires.</summary>
        public readonly float Stagger;
        public readonly int Extra;

        public ExplosionVariant(float main, float others, float wide, float tall, float stagger, int extra)
        {
            Main = main;
            Others = others;
            Wide = wide;
            Tall = tall;
            Stagger = stagger;
            Extra = extra;
        }

        /// <summary>One big ball, twins, a chain, a tower, a cluster of many.</summary>
        public static readonly ExplosionVariant[] All =
        {
            new ExplosionVariant(1.10f, 0.95f, 1.0f, 1.0f, 0.05f, 0),
            new ExplosionVariant(0.86f, 1.45f, 1.3f, 0.7f, 0.07f, -1),
            new ExplosionVariant(0.90f, 1.10f, 1.8f, 0.6f, 0.10f, 1),
            new ExplosionVariant(0.95f, 1.05f, 0.7f, 1.7f, 0.08f, 0),
            new ExplosionVariant(0.92f, 1.00f, 1.3f, 1.2f, 0.06f, 2),
        };
    }

    /// <summary>Picks a variant per kind of explosion, never the same twice in a row.</summary>
    public sealed class VariantPicker
    {
        private readonly int[] _last;
        private readonly System.Random _random;

        public VariantPicker(int kinds, System.Random random)
        {
            _random = random;
            _last = new int[kinds];
            for (int i = 0; i < kinds; i++) _last[i] = -1;
        }

        public int Next(int kind)
        {
            int count = ExplosionVariant.All.Length;
            int pick = _last[kind] < 0 ? _random.Next(count) : (_last[kind] + 1 + _random.Next(count - 1)) % count;
            _last[kind] = pick;
            return pick;
        }
    }
}
