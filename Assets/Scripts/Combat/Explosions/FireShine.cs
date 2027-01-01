using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Collects all burning places of a frame and hands them to the shaders of ground, houses and
    /// trees, which then glow orange up to a few hundred metres away (JwFireLight in Damage.hlsl).
    /// </summary>
    public sealed class FireShine
    {
        private const int Most = 14;
        private static readonly int FiresId = Shader.PropertyToID("_JwFires"), CountId = Shader.PropertyToID("_JwFireCount");

        private readonly Vector4[] _fires = new Vector4[Most];
        private int _count;

        public void Begin()
        {
            _count = 0;
        }

        public void Add(Vector3 position, float brightness)
        {
            if (_count < Most && brightness > 0.01f) _fires[_count++] = new Vector4(position.x, position.y, position.z, brightness);
        }

        public void Publish()
        {
            if (_count > 0) Shader.SetGlobalVectorArray(FiresId, _fires);
            Shader.SetGlobalFloat(CountId, _count);
        }

        public void Clear()
        {
            _count = 0;
            Publish();
        }

        /// <summary>Uneven brightness around 1, different for every fire.</summary>
        public static float Flicker(float time, int fire)
        {
            return 0.72f + 0.56f * Mathf.PerlinNoise(time * 7f, fire * 3.7f);
        }
    }
}
