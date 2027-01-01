using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// The cloud of the atomic bomb: a head that climbs out of the fireball and rolls over its own edge,
    /// on a stem of smoke. While it climbs the head is made anew all the time from short-lived puffs;
    /// at the top it gets long-lived ones and drifts away.
    /// </summary>
    public sealed class MushroomClouds
    {
        private const int Count = 2;
        private const float Interval = 0.1f, ClimbSeconds = 15f, SettleSeconds = 6.5f;

        private struct Cloud
        {
            public Vector3 Foot;
            public float Height, Width, Age, Next, Life;
            public Color Color;
        }

        private readonly ExplosionFx _fx;
        private readonly Cloud[] _clouds = new Cloud[Count];
        private int _next;

        public MushroomClouds(ExplosionFx fx)
        {
            _fx = fx;
            for (int i = 0; i < Count; i++) _clouds[i].Age = ClimbSeconds;
        }

        public void Raise(Vector3 foot, float height, float fireball, float life, Color color)
        {
            _clouds[_next] = new Cloud { Foot = foot, Height = height, Width = fireball, Life = life, Color = color };
            _next = (_next + 1) % Count;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_clouds[i].Age >= ClimbSeconds) continue;
                _clouds[i].Age += dt;
                _clouds[i].Next -= dt;
                if (_clouds[i].Next > 0f) continue;
                _clouds[i].Next = Interval;
                Puff(_clouds[i]);
            }
        }

        private void Puff(in Cloud cloud)
        {
            float climbed = FireRules.MushroomHeight(cloud.Height, cloud.Age), speed = FireRules.MushroomSpeed(cloud.Height, cloud.Age);
            float share = climbed / cloud.Height, ring = cloud.Width * Mathf.Lerp(0.4f, 1.05f, share);
            bool settling = cloud.Age > ClimbSeconds - SettleSeconds;
            // Long-lived puffs need seconds to grow, so they start larger.
            float grown = settling ? 1.55f : 1f;
            Vector3 head = cloud.Foot + Vector3.up * climbed;
            float heat = Mathf.Clamp01(1f - cloud.Age / 9f);
            for (int i = 0; i < 6; i++)
            {
                // Around the ring: outwards on top, back in below.
                float turn = Random.value * Mathf.PI * 2f, roll = Random.value * Mathf.PI * 2f;
                Vector3 side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Vector3 place = head + side * (ring * (0.62f + 0.38f * Mathf.Cos(roll))) + Vector3.up * (ring * 0.36f * Mathf.Sin(roll));
                Vector3 rolling = (side * Mathf.Sin(roll) - Vector3.up * Mathf.Cos(roll)) * (speed * 0.3f);
                float life = settling ? cloud.Life * Random.Range(0.7f, 1f) : Random.Range(2.4f, 3.6f);
                _fx.CloudPuff(place, Vector3.up * speed + rolling, ring * grown * Random.Range(0.42f, 0.7f), life, cloud.Color, heat * (Mathf.Sin(roll) < 0f ? 1f : 0.45f));
            }
            // Top of the head, so it is no open ring.
            _fx.CloudPuff(head + Vector3.up * (ring * 0.3f) + Random.insideUnitSphere * (ring * 0.35f), Vector3.up * speed, ring * grown * 0.75f,
                settling ? cloud.Life : 3f, cloud.Color, heat * 0.3f);
            // The stem stays where it is made; it widens towards the ground.
            for (int i = 0; i < 2; i++)
            {
                float at = Random.value, wide = cloud.Width * Mathf.Lerp(0.34f, 0.2f, Mathf.Clamp01(at * 2f));
                Vector2 off = Random.insideUnitCircle * (wide * 0.4f);
                _fx.CloudPuff(cloud.Foot + new Vector3(off.x, at * climbed * 0.95f, off.y), Vector3.up * (speed * 0.25f), wide * Random.Range(0.8f, 1.15f),
                    cloud.Life * Random.Range(0.45f, 0.8f), cloud.Color * 0.9f, heat * 0.5f * (1f - at));
            }
        }
    }
}
