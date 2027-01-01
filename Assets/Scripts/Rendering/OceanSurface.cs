using System.Threading.Tasks;
using JetWars.Ports.WickedEngine;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Rendering
{
    /// <summary>
    /// Waves of rivers and harbour from a real wave spectrum (<see cref="OceanWaves"/>). Another thread
    /// works out the next moment while the last one is shown. The water shader reads slopes and foam.
    /// </summary>
    public sealed class OceanSurface
    {
        private const int Size = 128;
        private const float PatchMetres = 190f, Pace = 0.85f;
        private static readonly int WavesId = Shader.PropertyToID("_JwOcean"), InfoId = Shader.PropertyToID("_JwOceanInfo");

        private readonly OceanWaves _waves;
        private readonly ushort[] _pixels = new ushort[Size * Size * 4];
        private readonly Texture2D _texture;
        private readonly System.Action _calculate;
        private Task _work;
        private float _time;

        public OceanSurface(Vector2 wind)
        {
            // Wind speed in cm/s. 14 m/s makes waves up to about 20 m long.
            _waves = new OceanWaves(Size, PatchMetres * 100f, wind, 1400f, 0.07f, 1.3f, 0.12f, 77);
            _texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, true, true)
            {
                name = "OceanWaves", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave,
            };
            _calculate = Calculate;
            Calculate();
            Upload();
        }

        /// <summary>Roughness 0 = light breeze, 1 = storm.</summary>
        public void Publish(float roughness)
        {
            Shader.SetGlobalTexture(WavesId, _texture);
            Shader.SetGlobalVector(InfoId, new Vector4(1f / PatchMetres, Mathf.Lerp(0.55f, 1.7f, roughness), Mathf.Lerp(0.15f, 1f, roughness), 1f));
        }

        public void Step(float time)
        {
            if (_work != null)
            {
                if (!_work.IsCompleted) return;
                if (_work.Status == TaskStatus.RanToCompletion) Upload();
                else Debug.LogException(_work.Exception);
            }
            _time = time * Pace;
            _work = Task.Run(_calculate);
        }

        public void Dispose()
        {
            try { _work?.Wait(); }
            catch (System.AggregateException) { } // the texture goes away anyway
            _work = null;
            Shader.SetGlobalVector(InfoId, Vector4.zero);
            CoreUtils.Destroy(_texture);
        }

        private void Calculate()
        {
            _waves.Update(_time);
            Vector4[] output = _waves.Output;
            for (int i = 0; i < output.Length; i++)
            {
                _pixels[i * 4] = Mathf.FloatToHalf(output[i].x);
                _pixels[i * 4 + 1] = Mathf.FloatToHalf(output[i].y);
                _pixels[i * 4 + 2] = Mathf.FloatToHalf(output[i].z);
                _pixels[i * 4 + 3] = Mathf.FloatToHalf(output[i].w * 0.01f);
            }
        }

        private void Upload()
        {
            _texture.SetPixelData(_pixels, 0);
            _texture.Apply(true);
        }
    }
}
