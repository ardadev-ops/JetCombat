using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Fire and smoke with real depth. A fixed set of boxes; the shader SimulatedVolume looks through the
    /// simulation inside each one. Nothing is created while the game runs, the volumes are unpacked once at the start.
    /// </summary>
    public sealed class SimulatedVolumes
    {
        /// <summary>Drawing orders of all clouds. Sparks and everything else that lies on top of them comes after Nearest.</summary>
        public const int Farthest = 20, Nearest = 30000;
        private const int DetailSize = 128;
        private static readonly int PlaceId = Shader.PropertyToID("_Place"), TurnId = Shader.PropertyToID("_Turn"), BoxId = Shader.PropertyToID("_BoxSize"),
            PlayId = Shader.PropertyToID("_Play"), LookId = Shader.PropertyToID("_Look"), TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_JwFireGlow");

        private sealed class Cloud
        {
            public MeshRenderer Renderer;
            public CardShow Show;
            public Vector3 Foot;
            public float Scale, Age, Nudge;
            public bool Used;
        }

        private readonly VolumeSheet[] _sheets;
        private readonly Material[] _materials;
        private readonly Texture3D[] _textures;
        private readonly Cloud[] _clouds;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Mesh _box;

        public int Playing { get; private set; }

        public SimulatedVolumes(Transform parent, VolumeSheet[] sheets, TextAsset detail, int count)
        {
            _sheets = sheets;
            _box = CreateBox();
            _materials = new Material[sheets.Length];
            _textures = new Texture3D[sheets.Length * 4 + 1];

            // Unpacking is the slow part, so every file gets its own thread.
            Task<byte[]>[] work = new Task<byte[]>[sheets.Length + 1];
            for (int i = 0; i < work.Length; i++)
            {
                byte[] packed = i < sheets.Length ? sheets[i].data.bytes : detail.bytes;
                int size = i < sheets.Length ? sheets[i].Size : DetailSize * DetailSize * DetailSize;
                work[i] = Task.Run(() => VolumeSheet.Unpack(packed, size));
            }
            Texture3D puffs = Create("Detail", new Vector3Int(DetailSize, DetailSize, DetailSize), TextureFormat.R8, TextureWrapMode.Repeat, work[sheets.Length].Result, 0);
            _textures[sheets.Length * 4] = puffs;
            for (int i = 0; i < sheets.Length; i++)
            {
                VolumeSheet s = sheets[i];
                byte[] raw = work[i].Result;
                Vector3Int fine = new Vector3Int(s.fine.x * s.columns, s.fine.y * s.rows, s.fine.z), coarse = new Vector3Int(s.coarse.x * s.columns, s.coarse.y * s.rows, s.coarse.z);
                int first = fine.x * fine.y * fine.z * 2, next = coarse.x * coarse.y * coarse.z * 4;
                _textures[i * 4] = Create(s.name + " smoke", fine, TextureFormat.RG16, TextureWrapMode.Clamp, raw, 0);
                _textures[i * 4 + 1] = Create(s.name + " light A", coarse, TextureFormat.RGBA32, TextureWrapMode.Clamp, raw, first);
                _textures[i * 4 + 2] = Create(s.name + " light B", coarse, TextureFormat.RGBA32, TextureWrapMode.Clamp, raw, first + next);
                _textures[i * 4 + 3] = Create(s.name + " motion", coarse, TextureFormat.RGBA32, TextureWrapMode.Clamp, raw, first + next * 2);
                Material material = new Material(s.material);
                material.SetTexture("_Fine", _textures[i * 4]);
                material.SetTexture("_VolumeA", _textures[i * 4 + 1]);
                material.SetTexture("_VolumeB", _textures[i * 4 + 2]);
                material.SetTexture("_Velocity", _textures[i * 4 + 3]);
                material.SetTexture("_Detail", puffs);
                material.SetVector("_Sheet", new Vector4(s.columns, s.rows, s.thick, s.speed));
                material.SetVector("_FineSize", new Vector4(s.fine.x, s.fine.y, s.fine.z, 0f));
                material.SetVector("_CoarseSize", new Vector4(s.coarse.x, s.coarse.y, s.coarse.z, s.middle));
                _materials[i] = material;
            }

            _clouds = new Cloud[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("SimulatedVolume_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = _box;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                _clouds[i] = new Cloud { Renderer = renderer };
            }
        }

        /// <summary>Starts a cloud. "Sheet" counts in the list of volumes. "nudge" moves it forward in the drawing order (metres).</summary>
        public void Play(in CardShow show, float scale, float nudge)
        {
            Cloud cloud = _clouds[0];
            foreach (Cloud other in _clouds)
            {
                if (!other.Used)
                {
                    cloud = other;
                    break;
                }
                // All in use: the one closest to its end makes room.
                if (other.Age / other.Show.Life > cloud.Age / cloud.Show.Life) cloud = other;
            }
            if (!cloud.Used) Playing++;
            cloud.Used = true;
            cloud.Show = show;
            cloud.Scale = scale;
            cloud.Nudge = nudge;
            cloud.Age = -show.Wait;
            cloud.Foot = show.Foot;
            cloud.Renderer.sharedMaterial = _materials[show.Sheet];
            cloud.Renderer.enabled = false;
        }

        public void Clear()
        {
            foreach (Cloud cloud in _clouds)
            {
                cloud.Used = false;
                cloud.Renderer.enabled = false;
            }
            Playing = 0;
        }

        public void Dispose()
        {
            Remove(_box);
            foreach (Material material in _materials) Remove(material);
            foreach (Texture3D texture in _textures) Remove(texture);
        }

        private static void Remove(Object thing)
        {
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }

        /// <summary>Clouds on the ground sink to the floor of a crater that has just opened.</summary>
        public void Settle(Craters craters)
        {
            foreach (Cloud cloud in _clouds)
            {
                Vector3 up = Vector3.up;
                if (cloud.Used && cloud.Show.Settles) craters.Settle(ref cloud.Show.Foot, ref up);
            }
        }

        /// <summary>"glow" holds the firelight of every blast.</summary>
        public void Step(float dt, Vector3 eye, Vector4[][] glow)
        {
            if (Playing == 0) return;
            foreach (Cloud cloud in _clouds)
            {
                if (!cloud.Used) continue;
                cloud.Age += dt;
                if (cloud.Age < 0f) continue;
                if (cloud.Age >= cloud.Show.Life)
                {
                    cloud.Used = false;
                    cloud.Renderer.enabled = false;
                    Playing--;
                    continue;
                }
                CardShow s = cloud.Show;
                float travelled = s.Brake > 0f ? (1f - Mathf.Exp(-s.Brake * cloud.Age)) / s.Brake : cloud.Age;
                cloud.Foot = s.Foot + s.Drift * travelled;
                if (!FiniteWatch.IsFinite(cloud.Foot))
                {
                    Debug.LogWarning("[JetWars] Wolke ohne gültigen Ort entfernt: " + _sheets[s.Sheet].name);
                    cloud.Used = false;
                    cloud.Renderer.enabled = false;
                    Playing--;
                    continue;
                }
                _block.SetVectorArray(GlowId, glow[s.Blast]);
                Draw(cloud, _sheets[s.Sheet]);
                cloud.Renderer.sortingOrder = Order(Vector3.Distance(cloud.Foot, eye) - cloud.Nudge);
            }
        }

        /// <summary>Drawing order: farther ones first, in steps of half a metre up to 15 km.</summary>
        public static int Order(float distance)
        {
            return Mathf.Clamp(Nearest - Mathf.RoundToInt(distance * 2f), Farthest, Nearest);
        }

        private void Draw(Cloud cloud, VolumeSheet sheet)
        {
            CardShow s = cloud.Show;
            float scale = cloud.Scale * (1f + s.Grow * cloud.Age / s.Life);
            Vector4 play = sheet.At(s.Start + cloud.Age);
            int a = (int)play.x, b = (int)play.y;
            float enter = s.FadeIn > 0f ? Mathf.SmoothStep(0f, 1f, cloud.Age / s.FadeIn) : 1f;
            float torn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.TearFrom, s.Life, cloud.Age));
            float swelling = (sheet.half[b] - sheet.half[a]) / play.w / Mathf.Max(0.1f, sheet.half[a]);

            _block.SetVector(PlaceId, new Vector4(cloud.Foot.x, cloud.Foot.y, cloud.Foot.z, scale));
            _block.SetVector(TurnId, new Vector4(Mathf.Cos(s.Yaw), Mathf.Sin(s.Yaw), (s.Start + cloud.Age) / 0.35f, swelling));
            _block.SetVector(BoxId, new Vector4(sheet.half[a], sheet.top[a], sheet.half[b], sheet.top[b]));
            _block.SetVector(PlayId, play);
            _block.SetVector(LookId, new Vector4(s.Cover * enter, torn, s.Fire, s.FadeTop));
            _block.SetVector(TintId, s.Tint);
            cloud.Renderer.SetPropertyBlock(_block);
            // The shader places the corners itself, so Unity has to be told where the box is.
            float half = Mathf.Max(sheet.half[a], sheet.half[b]) * scale * 1.42f, top = Mathf.Max(sheet.top[a], sheet.top[b]) * scale;
            cloud.Renderer.bounds = new Bounds(cloud.Foot + Vector3.up * (top * (0.5f - sheet.middle)), new Vector3(half * 2f, top, half * 2f));
            cloud.Renderer.enabled = true;
        }

        private static Texture3D Create(string title, Vector3Int size, TextureFormat format, TextureWrapMode wrap, byte[] raw, int from)
        {
            Texture3D texture = new Texture3D(size.x, size.y, size.z, format, false)
            {
                name = title, wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            byte[] part = raw;
            int length = size.x * size.y * size.z * (format == TextureFormat.R8 ? 1 : format == TextureFormat.RG16 ? 2 : 4);
            if (from != 0 || raw.Length != length)
            {
                part = new byte[length];
                System.Buffer.BlockCopy(raw, from, part, 0, length);
            }
            texture.SetPixelData(part, 0);
            texture.Apply(false, true);
            return texture;
        }

        private static Mesh CreateBox()
        {
            Mesh mesh = new Mesh { name = "SimulatedVolume" };
            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 4) != 0 ? 0.5f : -0.5f, (i & 2) != 0 ? 0.5f : -0.5f, (i & 1) != 0 ? 0.5f : -0.5f);
            mesh.vertices = corners;
            // Clockwise seen from outside, as Unity wants it.
            mesh.triangles = new[] { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
