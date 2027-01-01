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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [Tooltip("Lit smoke; without it the smoke falls back to a flat colour.")]
        [SerializeField] private Shader smokeShader;

        private ParticleSystem _fire;
        private ParticleSystem _shock;
        private ParticleSystem _debris;
        private Material _shockMaterial;
        private Texture2D _shockTexture;
        private Material _trailMaterial;
        private ParticleSystem _sparks;
        private ParticleSystem _smoke;
        private ParticleSystem _exhaust;
        private float _flashScale = 0.9f;
        private float _flashRoll;
        private Material _fireMaterial;
        private Material _sparkMaterial;
        private Material _smokeMaterial;
        private Material _flashMaterial;
        private Texture2D _flashTexture;
        private Texture2D _puffTexture;
        private Texture2D _sparkTexture;
        private GameObject _flash;
        private Light _flashLight;
        private float _flashUntil = -1f;
        private float _flashIntensity;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Without a texture every particle would be a hard-edged square.
            _puffTexture = CreateParticleTexture(128, true);
            _sparkTexture = CreateParticleTexture(32, false);

            // The legacy additive particle shader is always available in the editor and gives
            // proper additive blending; Sprites/Default is only a fallback. Brightness above 1
            // comes from the material tint so the bloom pass makes the effects glow.
            _fireMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Additive", new Color(1.9f, 0.85f, 0.35f, 1f), _puffTexture);
            _sparkMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Additive", new Color(2.4f, 1.5f, 0.75f, 1f), _sparkTexture);
            // 0.5 alpha because the legacy particle shader doubles the tint (2 * tint * vertex).
            _smokeMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Alpha Blended", new Color(0.5f, 0.5f, 0.5f, 0.5f), _puffTexture);
            if (smokeShader != null && _smokeMaterial != null) _smokeMaterial.shader = smokeShader;
            _shockTexture = CreateRingTexture(128);
            _shockMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Additive", new Color(0.55f, 0.5f, 0.45f, 0.5f), _shockTexture);
            _flashMaterial = CreateFlashMaterial();
            BuildMuzzleFlash();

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
            _shock = CreateSystem("Shockwave", _shockMaterial, 0f, new GradientKey[]
            {
                new GradientKey(Color.white, 0f),
                new GradientKey(new Color(1f, 0.85f, 0.7f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 0.08f, 0f, 3f), new Keyframe(1f, 1f, 0.3f, 0f)));
            BuildDebris();
            // Rocket smoke starts as a thin jet and keeps billowing out.
            _exhaust = CreateSystem("RocketSmoke", _smokeMaterial, 0f, new GradientKey[]
            {
                new GradientKey(Color.white, 0f),
                new GradientKey(new Color(0.86f, 0.88f, 0.92f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(0.15f, 0.5f), new Keyframe(1f, 1f)));
            ParticleSystem.MainModule exhaustMain = _exhaust.main;
            exhaustMain.maxParticles = 2500;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyRuntimeMaterial(_fireMaterial);
            DestroyRuntimeMaterial(_sparkMaterial);
            DestroyRuntimeMaterial(_smokeMaterial);
            DestroyRuntimeMaterial(_flashMaterial);
            DestroyRuntimeMaterial(_shockMaterial);
            DestroyRuntimeMaterial(_trailMaterial);
            if (_shockTexture != null) Destroy(_shockTexture);
            if (_flashTexture != null) Destroy(_flashTexture);
            if (_puffTexture != null) Destroy(_puffTexture);
            if (_sparkTexture != null) Destroy(_sparkTexture);
        }

        private void Update()
        {
            if (_flash == null) return;
            if (Time.time < _flashUntil)
            {
                float remaining = Mathf.Clamp01((_flashUntil - Time.time) / 0.055f);
                _flashLight.intensity = _flashIntensity * remaining;
                _flash.transform.localScale = Vector3.one * (_flashScale * (1f + (1f - remaining) * 0.6f));
                if (Camera.main != null) _flash.transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, _flashRoll);
            }
            else if (_flash.activeSelf)
            {
                _flash.SetActive(false);
                _flashLight.intensity = 0f;
            }
        }

        private static void DestroyRuntimeMaterial(Material material)
        {
            if (material != null) Destroy(material);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Brief HDR muzzle flash, point light, sparks and smoke at a cannon muzzle.</summary>
        public void PlayMuzzleFlash(Vector3 position, Vector3 forward)
        {
            if (_flash != null)
            {
                _flash.transform.position = position + forward * 0.7f;
                // No two flashes look alike, so sustained fire flickers instead of glowing evenly.
                _flashScale = Random.Range(0.9f, 1.7f);
                _flashRoll = Random.Range(0f, 90f);
                _flashIntensity = Random.Range(6f, 13f);
                _flash.transform.localScale = Vector3.one * _flashScale;
                if (Camera.main != null) _flash.transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, _flashRoll);
                _flash.SetActive(true);
                _flashLight.intensity = _flashIntensity;
                _flashUntil = Time.time + 0.055f;
            }

            if (_sparks != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector3 dir = (forward + Random.insideUnitSphere * 0.22f).normalized;
                    Emit(_sparks, position, dir * Random.Range(45f, 85f), Random.Range(0.18f, 0.32f),
                        Random.Range(0.05f, 0.11f), new Color(1f, 0.9f, 0.55f, 1f));
                }
            }

            if (_smoke != null)
            {
                Vector3 dir = (forward + Random.insideUnitSphere * 0.4f).normalized;
                Emit(_smoke, position + forward * 0.5f, dir * Random.Range(6f, 14f), Random.Range(0.5f, 0.9f),
                    Random.Range(0.22f, 0.42f), new Color(0.55f, 0.52f, 0.48f, 0.4f));
            }
        }

        /// <summary>Fireball, sparks and smoke for a destroyed drone.</summary>
        public void PlayExplosion(Vector3 position, float scale)
        {
            if (_fire == null) return;

            // White-hot instant, then the pressure wave, then fire, wreckage and smoke.
            Emit(_fire, position, Vector3.zero, 26f * scale, 0.09f, Color.white);
            Emit(_shock, position, Vector3.zero, 62f * scale, 0.38f, new Color(1f, 1f, 1f, 0.55f));
            for (int i = 0; i < 9; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f + 0.1f;
                Emit(_debris, position + dir * 2f * scale, dir * Random.Range(18f, 48f) * scale, Random.Range(0.35f, 0.9f) * scale,
                    Random.Range(1.4f, 2.6f), new Color(0.12f, 0.11f, 0.1f, 1f));
            }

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
                // A dark cloud stays behind for a few seconds and marks where the drone went down.
                for (int i = 0; i < 8; i++)
                {
                    Vector3 dir = Random.insideUnitSphere;
                    Emit(_smoke, position + dir * 5f * scale, dir * 3f + Vector3.up * 2.5f, Random.Range(11f, 19f) * scale,
                        Random.Range(3f, 5.5f), new Color(0.13f, 0.125f, 0.12f, 0.5f));
                }
            }
        }

        /// <summary>One puff of fire and black smoke behind a falling wreck.</summary>
        public void PlayWreckSmoke(Vector3 position, Vector3 velocity)
        {
            if (_fire == null || _smoke == null) return;
            Emit(_fire, position, velocity * 0.7f + Random.insideUnitSphere * 3f, Random.Range(3f, 5.5f), Random.Range(0.2f, 0.4f), new Color(1f, 0.8f, 0.55f, 1f));
            Emit(_smoke, position, velocity * 0.12f + Random.insideUnitSphere * 2f, Random.Range(5f, 9f), Random.Range(2.2f, 3.6f), new Color(0.1f, 0.095f, 0.09f, 0.6f));
        }

        /// <summary>Rocket smoke along a missile's path, evenly spaced at every speed and frame rate.</summary>
        public void PlayMissileSmoke(Vector3 from, Vector3 to, ref float carry)
        {
            const float spacing = 6f;
            if (_exhaust == null) return;
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.001f) return;
            Vector3 direction = path / length;
            float at = spacing - carry;
            for (; at <= length; at += spacing)
            {
                // Pushed back by the motor, then left hanging and drifting apart.
                Emit(_exhaust, from + direction * at + Random.insideUnitSphere * 0.4f, direction * -4f + Random.insideUnitSphere * 1.6f + Vector3.up * 0.4f,
                    Random.Range(6f, 10f), Random.Range(3.2f, 5.5f), new Color(0.93f, 0.94f, 0.96f, 0.42f));
            }
            carry = length - (at - spacing);
        }

        /// <summary>A round striking the ground or a building: a spray of dust and a few sparks.</summary>
        public void PlayGroundHit(Vector3 point, Vector3 normal)
        {
            if (_smoke == null || _sparks == null) return;
            for (int i = 0; i < 2; i++)
            {
                Vector3 dir = (normal + Random.insideUnitSphere * 0.3f).normalized;
                Emit(_smoke, point + normal * 0.5f, dir * Random.Range(6f, 16f), Random.Range(2.5f, 5f), Random.Range(0.6f, 1.3f),
                    new Color(0.5f, 0.45f, 0.37f, 0.5f));
            }
            Emit(_sparks, point + normal * 0.2f, (normal + Random.insideUnitSphere * 0.8f).normalized * Random.Range(15f, 40f),
                Random.Range(0.25f, 0.5f), Random.Range(0.12f, 0.28f), new Color(1f, 0.85f, 0.6f, 1f));
        }

        /// <summary>Small spark shower where a round hits a drone or the world.</summary>
        public void PlayImpact(Vector3 point, Vector3 normal, bool strong)
        {
            if (_sparks == null) return;

            // Explosive shells: a short flash and a grey puff on the hull.
            Emit(_fire, point, Vector3.zero, Random.Range(3f, 5f), 0.1f, new Color(1f, 0.9f, 0.7f, 1f));
            Emit(_smoke, point, normal * 3f + Random.insideUnitSphere * 2f, Random.Range(1.5f, 2.8f), Random.Range(0.4f, 0.8f), new Color(0.3f, 0.29f, 0.28f, 0.45f));

            int count = strong ? 9 : 3;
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

        /// <summary>Tumbling fragments that fall and drag a line of smoke behind them.</summary>
        private void BuildDebris()
        {
            _debris = CreateSystem("Debris", _sparkMaterial, 2f, new GradientKey[]
            {
                new GradientKey(new Color(1f, 0.7f, 0.35f), 0f),
                new GradientKey(new Color(0.7f, 0.25f, 0.08f), 1f),
            }, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.5f)));
            ParticleSystem.TrailModule trails = _debris.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.lifetime = 0.35f;
            trails.minVertexDistance = 1.2f;
            trails.dieWithParticles = false;
            trails.inheritParticleColor = false;
            trails.sizeAffectsWidth = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 2.6f)));
            trails.colorOverLifetime = new Color(0.16f, 0.15f, 0.14f, 0.6f);
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(fade);
            _trailMaterial = CreateParticleMaterial("Legacy Shaders/Particles/Alpha Blended", new Color(0.5f, 0.5f, 0.5f, 0.5f), Texture2D.whiteTexture);
            _debris.GetComponent<ParticleSystemRenderer>().trailMaterial = _trailMaterial;
        }

        /// <summary>Thin ring with a sharp outer and a soft inner edge.</summary>
        private static Texture2D CreateRingTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.SmoothStep(0f, 1f, (0.97f - d) / 0.05f) * Mathf.Exp(-(0.95f - d) * 11f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, d < 0.95f ? alpha : Mathf.Clamp01((0.97f - d) / 0.02f));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void BuildMuzzleFlash()
        {
            _flash = new GameObject("MuzzleFlash");
            _flash.transform.SetParent(transform, false);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "FlashQuad";
            quad.transform.SetParent(_flash.transform, false);
            quad.transform.localScale = Vector3.one * 3.2f;
            MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _flashMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            GameObject lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(_flash.transform, false);
            _flashLight = lightGo.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1f, 0.72f, 0.32f);
            _flashLight.range = 28f;
            _flashLight.intensity = 0f;
            _flashLight.shadows = LightShadows.None;

            _flash.SetActive(false);
        }

        private Material CreateFlashMaterial()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _flashTexture = texture;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-d * d * 14f);
                    float star = Mathf.Exp(-Mathf.Abs(dx) * 22f) * Mathf.Exp(-Mathf.Abs(dy) * 2.5f)
                               + Mathf.Exp(-Mathf.Abs(dy) * 22f) * Mathf.Exp(-Mathf.Abs(dx) * 2.5f);
                    float alpha = Mathf.Clamp01(core + star * 0.65f) * Mathf.Clamp01((1f - d) * 4f);
                    pixels[y * size + x] = new Color(1f, 0.72f, 0.28f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();

            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            Material material = new Material(shader);
            material.mainTexture = texture;
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", new Color(3.2f, 2f, 0.8f, 1f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(3.2f, 2f, 0.8f, 1f));
            return material;
        }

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

        /// <summary>Soft round sprite; <paramref name="billowy"/> breaks it up into a smoke-like puff.</summary>
        private static Texture2D CreateParticleTexture(int size, bool billowy)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float shade = 1f;
                    float alpha;
                    if (billowy)
                    {
                        float noise = Mathf.PerlinNoise(dx * 2.2f + 11.3f, dy * 2.2f + 5.7f) * 0.65f
                                    + Mathf.PerlinNoise(dx * 5.1f + 31.9f, dy * 5.1f + 17.2f) * 0.35f;
                        // The noise pushes the rim inwards but never past the quad's border.
                        alpha = Mathf.SmoothStep(0f, 1f, (1f - d - noise * 0.35f) * 2.4f);
                        shade = Mathf.Lerp(0.7f, 1f, noise);
                    }
                    else
                    {
                        alpha = Mathf.Exp(-d * d * 5f) * Mathf.Clamp01((1f - d) * 4f);
                    }
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Material CreateParticleMaterial(string legacyShaderName, Color tint, Texture2D texture)
        {
            Shader shader = Shader.Find(legacyShaderName);
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            Material material = new Material(shader);
            material.mainTexture = texture;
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
            main.maxParticles = 900;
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
            // Flying through an explosion must not fill the screen with one swelling puff.
            renderer.maxParticleSize = 0.25f;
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
