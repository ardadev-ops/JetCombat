using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Real lights of explosions: a hard flash of a tenth of a second, then the flickering, dying glow
    /// of the fireball. The smoke shader gets the same lights, so clouds glow from within, and
    /// FireShine carries them on to ground, houses and trees.
    /// </summary>
    public sealed class BlastLights
    {
        private const int Count = 6;
        private const float FlashSeconds = 0.1f;
        private static readonly int BlastsId = Shader.PropertyToID("_JwBlasts");

        private readonly Light[] _lights = new Light[Count];
        private readonly Vector3[] _velocity = new Vector3[Count];
        private readonly float[] _age = new float[Count], _life = new float[Count], _power = new float[Count];
        private readonly Vector4[] _shader = new Vector4[Count];
        private readonly FireShine _shine;
        private float _clock;
        private bool _dark;

        public BlastLights(Transform parent, FireShine shine)
        {
            _shine = shine;
            for (int i = 0; i < Count; i++)
            {
                GameObject go = new GameObject("BlastLight_" + i);
                go.transform.SetParent(parent, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights[i] = light;
            }
            Shader.SetGlobalVectorArray(BlastsId, _shader);
        }

        public void Flash(Vector3 position, Vector3 velocity, float intensity, float range, float seconds)
        {
            // The weakest light makes room.
            int slot = 0;
            for (int i = 1; i < Count; i++) if (Strength(i) < Strength(slot)) slot = i;
            _age[slot] = 0f;
            _life[slot] = Mathf.Max(FlashSeconds, seconds);
            _power[slot] = intensity;
            _velocity[slot] = velocity;
            _lights[slot].transform.position = position;
            _lights[slot].range = range;
            _lights[slot].enabled = true;
            _dark = false;
        }

        public void Step(float dt)
        {
            _clock += dt;
            if (_dark) return;
            bool any = false;
            for (int i = 0; i < Count; i++)
            {
                Light light = _lights[i];
                float strength = Strength(i) * FireShine.Flicker(_clock, i);
                if (strength <= 0f)
                {
                    light.enabled = false;
                    _shader[i] = Vector4.zero;
                }
                else
                {
                    any = true;
                    light.intensity = strength;
                    float cooling = Mathf.Clamp01(_age[i] / _life[i]);
                    light.color = Color.Lerp(new Color(1f, 0.9f, 0.74f), new Color(1f, 0.45f, 0.14f), cooling * 1.6f);
                    light.transform.position += _velocity[i] * (Mathf.Exp(-2f * _age[i]) * dt);
                    Vector3 p = light.transform.position;
                    // Tuned to the eye: real falloff would leave the far side of the cloud black.
                    _shader[i] = new Vector4(p.x, p.y, p.z, Mathf.Min(16f, strength * 0.00045f));
                    _shine.Add(p, Mathf.Min(70f, strength * 0.0016f));
                }
                _age[i] += dt;
            }
            Shader.SetGlobalVectorArray(BlastsId, _shader);
            _dark = !any;
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                _life[i] = 0f;
                _shader[i] = Vector4.zero;
            }
            Shader.SetGlobalVectorArray(BlastsId, _shader);
        }

        private float Strength(int i)
        {
            if (_age[i] >= _life[i]) return 0f;
            float flash = Mathf.Clamp01(1f - _age[i] / FlashSeconds);
            float glow = 1f - _age[i] / _life[i];
            return _power[i] * (flash * 0.55f + glow * 0.45f);
        }
    }
}
