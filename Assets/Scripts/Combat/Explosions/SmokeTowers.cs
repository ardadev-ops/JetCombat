using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// The mushroom after a hit on the ground: a head of smoke that climbs fast, then slower, and
    /// leaves a stem behind. Fixed number, the oldest gives way.
    /// </summary>
    public sealed class SmokeTowers
    {
        private const int Count = 10;
        private const float Interval = 0.13f, Seconds = 6.5f;

        private struct Tower
        {
            public Vector3 Foot;
            public float Height, Age, Next, Life;
            public Color Color;
        }

        private readonly ExplosionFx _fx;
        private readonly Tower[] _towers = new Tower[Count];
        private int _next;

        public SmokeTowers(ExplosionFx fx)
        {
            _fx = fx;
            for (int i = 0; i < Count; i++) _towers[i].Age = Seconds;
        }

        public void Raise(Vector3 foot, float height, float life, Color color)
        {
            if (!BlastPainter.AllowsTower(foot, height)) return;
            _towers[_next] = new Tower { Foot = foot, Height = height, Life = life, Color = color };
            _next = (_next + 1) % Count;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_towers[i].Age >= Seconds) continue;
                _towers[i].Age += dt;
                _towers[i].Next -= dt;
                if (_towers[i].Next > 0f) continue;
                _towers[i].Next = Interval;
                Tower tower = _towers[i];
                float climbed = FireRules.TowerHeight(tower.Height, tower.Age);
                float share = climbed / tower.Height;
                // Wind leans the tower, more so further up.
                Vector3 head = tower.Foot + new Vector3(share * share * 0.16f * tower.Height, climbed, share * share * 0.07f * tower.Height);
                // Several small puffs side by side: one large one per step looks like a stack of balls.
                float wide = tower.Height * Mathf.Lerp(0.17f, 0.34f, share);
                for (int puff = 0; puff < 3; puff++) _fx.TowerPuff(head, wide, tower.Life, tower.Color, 1f - share);
            }
        }
    }
}
