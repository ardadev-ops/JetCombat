using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Pooled particle effects for bullet impacts and drone explosions (fireball, sparks, smoke).
    /// The particle systems and their materials are created at runtime, so the scene only needs
    /// one empty GameObject with this component on it.
    /// </summary>
    public sealed class CombatFx : MonoBehaviour
    {
        public static CombatFx Instance { get; private set; }

        private ParticleSystem _fire;
        private ParticleSystem _sparks;
        private ParticleSystem _smoke;
        private Material _fireMaterial;
        private Material _sparkMaterial;
        private Material _smokeMaterial;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // The legacy additive particle shader is always available in the editor and gives
            // proper additive blending; Sprites/Default is only a fallback. Brightness above 1
            // comes from the material tint so the bloom pass makes the effects glow.
            _fireMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Additive", new Color(1.9f, 0.85f, 0.35f, 1f));
            _sparkMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Additive", new Color(2.4f, 1.5f, 0.75f, 1f));
            // 0.5 alpha because the legacy particle shader doubles the tint (2 * tint * vertex).
            _smokeMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Alpha Blended", new Color(0.5f, 0.5f, 0.5f, 0.5f));

            _fire = CreateSystem("ExplosionFire", _fireMaterial, 0f, new GradientKey[]
            {
                new GradientKey(Color.white, 0f),
                new GradientKey(new Color(1f, 0.5f, 0.15f), 0.45f),
                new GradientKey(new Color(0.35f, 0.06f, 0.02f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.35f)));
            _sparks = CreateSystem("Sparks", _sparkMaterial, 0.35f, new GradientKey[]
            {
                new GradientKey(Color.white, 0f),
                new GradientKey(new Color(1f, 0.75f, 0.4f), 0.5f),
                new GradientKey(new Color(0.8f, 0.25f, 0.05f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 0.1f)));
            _smoke = CreateSystem("Smoke", _smokeMaterial, -0.02f, new GradientKey[]
            {
                new GradientKey(Color.white, 0f),
                new GradientKey(new Color(0.8f, 0.78f, 0.75f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1.3f)));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyRuntimeMaterial(_fireMaterial);
            DestroyRuntimeMaterial(_sparkMaterial);
            DestroyRuntimeMaterial(_smokeMaterial);
        }

        private static void DestroyRuntimeMaterial(Material material)
        {
            if (material != null) Destroy(material);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Fireball, sparks and smoke for a destroyed drone.</summary>
        public void PlayExplosion(Vector3 position, float scale)
        {
            if (_fire == null) return;

            for (int i = 0; i < 18; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = dir.y * 0.4f + 0.35f;
                Emit(_fire, position + Random.insideUnitSphere * 2.2f * scale, dir * Random.Range(3f, 12f) * scale,
                    Random.Range(4f, 9f) * scale, Random.Range(0.35f, 0.65f), new Color(1f, 0.85f, 0.65f, 1f));
            }

            if (_sparks != null)
            {
                for (int i = 0; i < 34; i++)
                {
                    Vector3 dir = Random.onUnitSphere;
                    Emit(_sparks, position + dir * 2f * scale, dir * Random.Range(22f, 75f) * scale,
                        Random.Range(0.25f, 0.55f) * scale, Random.Range(0.35f, 0.95f), new Color(1f, 0.85f, 0.6f, 1f));
                }
            }

            if (_smoke != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector3 dir = Random.insideUnitSphere;
                    Vector3 velocity = dir * Random.Range(2f, 9f) * scale + Vector3.up * Random.Range(1f, 4f);
                    Emit(_smoke, position + dir * 2f * scale, velocity, Random.Range(6f, 11f) * scale,
                        Random.Range(0.9f, 1.6f), new Color(0.2f, 0.19f, 0.18f, 0.55f));
                }
            }
        }

        /// <summary>Small spark shower where a round hits a drone or the world.</summary>
        public void PlayImpact(Vector3 point, Vector3 normal, bool strong)
        {
            if (_sparks == null) return;

            int count = strong ? 9 : 5;
            float speed = strong ? 1.4f : 1f;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (normal + Random.insideUnitSphere * 0.85f).normalized;
                Emit(_sparks, point + normal * 0.2f, dir * Random.Range(12f, 34f) * speed,
                    Random.Range(0.18f, 0.38f), Random.Range(0.12f, 0.3f), new Color(1f, 0.9f, 0.7f, 1f));
            }

            if (strong && _smoke != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 dir = (normal + Random.insideUnitSphere * 0.6f).normalized;
                    Emit(_smoke, point + normal * 0.3f, dir * Random.Range(1.5f, 4f), Random.Range(1.2f, 2.2f),
                        Random.Range(0.3f, 0.55f), new Color(0.25f, 0.24f, 0.22f, 0.35f));
                }
            }
        }

        // ------------------------------------------------------------------ setup helpers

        private struct GradientKey
        {
            public Color Color;
            public float Time;

            public GradientKey(Color color, float time)
            {
                Color = color;
                Time = time;
            }
        }

        private static Material CreateParticleMaterial(string legacyShaderName, Color tint)
        {
            Shader shader = Shader.Find(legacyShaderName);
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            Material material = new Material(shader);
            // Legacy particle shaders multiply by 2 * _TintColor; Sprites/Default uses _Color.
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint * 2f);
            return material;
        }

        private ParticleSystem CreateSystem(string name, Material material, float gravity, GradientKey[] colors, AnimationCurve sizeCurve)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;
            main.startColor = Color.white;
            main.gravityModifier = gravity;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            Gradient gradient = new Gradient();
            GradientColorKey[] colorKeys = new GradientColorKey[colors.Length];
            GradientAlphaKey[] alphaKeys =
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.35f),
                new GradientAlphaKey(0f, 1f),
            };
            for (int i = 0; i < colors.Length; i++)
            {
                colorKeys[i] = new GradientColorKey(colors[i].Color, colors[i].Time);
            }
            gradient.SetKeys(colorKeys, alphaKeys);

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Emission is off, so the system only runs the simulation for particles we emit manually.
            ps.Play();
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float lifetime, Color color)
        {
            ParticleSystem.EmitParams parameters = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = color,
                rotation = Random.Range(0f, 360f),
            };
            ps.Emit(parameters, 1);
        }
    }
}
