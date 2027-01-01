using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Tells the smoke shader about pressure waves, so smoke nearby is pushed aside and drifts back.</summary>
    public sealed class BlastWaves
    {
        private const int Count = 4;
        public const float Speed = 480f, Seconds = 5f;
        private static readonly int WavesId = Shader.PropertyToID("_JwWaves"), PushId = Shader.PropertyToID("_JwWavePush");

        private readonly Vector4[] _waves = new Vector4[Count], _push = new Vector4[Count];
        private readonly float[] _age = new float[Count], _size = new float[Count];
        private int _next;
        private bool _still;

        public BlastWaves()
        {
            Clear();
        }

        public void Start(Vector3 position, float size)
        {
            if (size <= 0f) return;
            _waves[_next] = new Vector4(position.x, position.y, position.z, 0f);
            _size[_next] = size;
            _age[_next] = 0f;
            _next = (_next + 1) % Count;
            _still = false;
        }

        public void Step(float dt)
        {
            if (_still) return;
            _still = true;
            for (int i = 0; i < Count; i++)
            {
                _age[i] += dt;
                bool alive = _age[i] < Seconds;
                _still &= !alive;
                _waves[i].w = _age[i] * Speed;
                // Reach, and metres of displacement: sudden, then easing back.
                float ease = 1f - _age[i] / Seconds;
                _push[i] = alive ? new Vector4(_size[i] * 0.75f, _size[i] * 0.13f * ease * ease, 0f, 0f) : Vector4.zero;
            }
            Publish();
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                _age[i] = Seconds;
                _push[i] = Vector4.zero;
            }
            _still = true;
            Publish();
        }

        private void Publish()
        {
            Shader.SetGlobalVectorArray(WavesId, _waves);
            Shader.SetGlobalVectorArray(PushId, _push);
        }
    }

    /// <summary>Where the air is still hot and torn after explosions. Flying through it makes the jet tremble.</summary>
    public sealed class HotAir
    {
        private const int Count = 16;
        private readonly Vector3[] _centres = new Vector3[Count];
        private readonly float[] _radius = new float[Count], _age = new float[Count];
        private int _next;

        public void Add(Vector3 centre, float radius)
        {
            _centres[_next] = centre;
            _radius[_next] = radius;
            _age[_next] = 0f;
            _next = (_next + 1) % Count;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < Count; i++) _age[i] += dt;
        }

        /// <summary>0..1 at a place.</summary>
        public float At(Vector3 position)
        {
            float most = 0f;
            for (int i = 0; i < Count; i++)
            {
                if (_radius[i] <= 0f) continue;
                most = Mathf.Max(most, BlastRules.Tremble((position - _centres[i]).magnitude, _radius[i], _age[i]));
            }
            return most;
        }
    }
}
