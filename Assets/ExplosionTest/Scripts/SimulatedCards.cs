using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>What one card shows. Times in seconds, sizes in metres.</summary>
    public struct CardShow
    {
        public int Sheet;
        public Vector3 Foot, Drift;
        /// <summary>How fast the drift dies down (share per second).</summary>
        public float Brake;
        public float Width, Grow;
        public float Start, Wait, Life, FadeIn, TearFrom;
        public float Cover, Fire, FadeTop, Lean, Below;
        public bool Mirrored;
        public Color Tint;
        /// <summary>The blast it belongs to; its fire lights it up.</summary>
        public int Blast;
        /// <summary>Volumes only: which way it points (radians), and whether it sinks to the floor of a new crater.</summary>
        public float Yaw;
        public bool Settles;
    }

    /// <summary>A fixed set of cards that play baked simulations. Nothing is created while the game runs.</summary>
    public sealed class SimulatedCards
    {
        private static readonly int PlaceId = Shader.PropertyToID("_Place"), SizeId = Shader.PropertyToID("_Size"), PlayId = Shader.PropertyToID("_Play"),
            LookId = Shader.PropertyToID("_Look"), TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_JwFireGlow");

        private readonly SimulationSheet[] _sheets;
        private readonly MeshRenderer[] _renderers;
        private readonly CardShow[] _shows;
        private readonly float[] _age;
        private readonly bool[] _used;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Mesh _quad;

        public SimulatedCards(Transform parent, SimulationSheet[] sheets, int count)
        {
            _sheets = sheets;
            _quad = CreateQuad();
            _renderers = new MeshRenderer[count];
            _shows = new CardShow[count];
            _age = new float[count];
            _used = new bool[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("SimulatedCard_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                _renderers[i] = renderer;
            }
        }

        public int Playing { get; private set; }

        public void Play(in CardShow show)
        {
            int slot = 0;
            for (int i = 0; i < _used.Length; i++)
            {
                if (!_used[i])
                {
                    slot = i;
                    break;
                }
                // All in use: the one closest to its end makes room.
                if (_age[i] / _shows[i].Life > _age[slot] / _shows[slot].Life) slot = i;
            }
            if (!_used[slot]) Playing++;
            _used[slot] = true;
            _shows[slot] = show;
            _age[slot] = -show.Wait;
            _renderers[slot].sharedMaterial = _sheets[show.Sheet].material;
            _renderers[slot].enabled = false;
        }

        public void Clear()
        {
            for (int i = 0; i < _used.Length; i++)
            {
                _used[i] = false;
                _renderers[i].enabled = false;
            }
            Playing = 0;
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(_quad);
            else Object.DestroyImmediate(_quad);
        }

        /// <summary>"glow" holds the firelight of every blast.</summary>
        public void Step(float dt, Vector3 eye, Vector4[][] glow)
        {
            if (Playing == 0) return;
            for (int i = 0; i < _used.Length; i++)
            {
                if (!_used[i]) continue;
                _age[i] += dt;
                float age = _age[i];
                if (age < 0f) continue;
                if (age >= _shows[i].Life)
                {
                    _used[i] = false;
                    _renderers[i].enabled = false;
                    Playing--;
                    continue;
                }
                _block.SetVectorArray(GlowId, glow[_shows[i].Blast]);
                Draw(_renderers[i], _shows[i], _sheets[_shows[i].Sheet], age);
                _renderers[i].sortingOrder = SimulatedVolumes.Order(Vector3.Distance(_renderers[i].bounds.center, eye));
            }
        }

        private void Draw(MeshRenderer renderer, in CardShow s, in SimulationSheet sheet, float age)
        {
            float width = s.Width * (1f + s.Grow * age / s.Life);
            float height = width * sheet.metres.y / sheet.metres.x;
            float travelled = s.Brake > 0f ? (1f - Mathf.Exp(-s.Brake * age)) / s.Brake : age;
            Vector3 foot = s.Foot + s.Drift * travelled;
            float enter = s.FadeIn > 0f ? Mathf.SmoothStep(0f, 1f, age / s.FadeIn) : 1f;
            float torn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.TearFrom, s.Life, age));

            _block.SetVector(PlaceId, new Vector4(foot.x, foot.y, foot.z, width));
            _block.SetVector(SizeId, new Vector4(height, s.Mirrored ? -1f : 1f, s.Lean, s.Below));
            _block.SetVector(PlayId, sheet.At(s.Start + age));
            _block.SetVector(LookId, new Vector4(s.Cover * enter, torn, s.Fire, s.FadeTop));
            _block.SetVector(TintId, s.Tint);
            renderer.SetPropertyBlock(_block);
            // The shader places the corners itself, so Unity has to be told where the card is.
            renderer.bounds = new Bounds(foot + Vector3.up * (height * 0.5f), Vector3.one * (Mathf.Max(width, height) * 1.5f));
            renderer.enabled = true;
        }

        private static Mesh CreateQuad()
        {
            Mesh mesh = new Mesh { name = "SimulatedCard" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
