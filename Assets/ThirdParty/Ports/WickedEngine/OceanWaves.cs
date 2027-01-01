// C# port of the ocean of Wicked Engine (MIT, Copyright Turanszki Janos, https://github.com/turanszkij/WickedEngine):
// wiOcean.cpp (Phillips spectrum), oceanSimulatorCS, oceanUpdateDisplacementMapCS and oceanUpdateGradientFoldingCS.
// Runs on the processor instead of the graphics card, with a plain radix-2 transform. Lengths in centimetres as there.
using UnityEngine;

namespace JetWars.Ports.WickedEngine
{
    public sealed class OceanWaves
    {
        private const float Gravity = 981f, HalfSqrt2 = 0.7071068f;

        /// <summary>Slope along x and z, folding of the surface (foam), height in centimetres.</summary>
        public readonly Vector4[] Output;
        public int Size { get; }
        public float PatchLength { get; }

        private readonly Vector2[] _h0;
        private readonly float[] _omega;
        private readonly float[] _re0, _im0, _re1, _im1, _rowRe, _rowIm, _cos, _sin, _dx, _dy, _dz;
        private readonly float _choppy;

        /// <param name="size">Power of two.</param>
        /// <param name="steepness">Mean slope of the finished surface; replaces the amplitude of the original.</param>
        public OceanWaves(int size, float patchLength, Vector2 wind, float windSpeed, float windDependency, float choppy, float steepness, int seed)
        {
            Size = size;
            PatchLength = patchLength;
            _choppy = choppy;
            int cells = size * size, side = size + 1;
            Output = new Vector4[cells];
            _h0 = new Vector2[side * side];
            _omega = new float[side * side];
            _re0 = new float[cells]; _im0 = new float[cells]; _re1 = new float[cells]; _im1 = new float[cells];
            _dx = new float[cells]; _dy = new float[cells]; _dz = new float[cells];
            _rowRe = new float[size]; _rowIm = new float[size];
            _cos = new float[size / 2]; _sin = new float[size / 2];
            for (int i = 0; i < size / 2; i++)
            {
                _cos[i] = Mathf.Cos(2f * Mathf.PI * i / size);
                _sin[i] = Mathf.Sin(2f * Mathf.PI * i / size);
            }

            System.Random random = new System.Random(seed);
            Vector2 direction = wind.normalized;
            double slopes = 0.0;
            for (int i = 0; i <= size; i++)
            {
                for (int j = 0; j <= size; j++)
                {
                    Vector2 k = new Vector2(j - size / 2f, i - size / 2f) * (2f * Mathf.PI / patchLength);
                    float phil = k == Vector2.zero ? 0f : Mathf.Sqrt(Phillips(k, direction, windSpeed, windDependency));
                    Vector2 h = new Vector2(phil * Gauss(random) * HalfSqrt2, phil * Gauss(random) * HalfSqrt2);
                    _h0[i * side + j] = h;
                    _omega[i * side + j] = Mathf.Sqrt(Gravity * k.magnitude);
                    slopes += 2.0 * h.sqrMagnitude * k.sqrMagnitude;
                }
            }
            float scale = steepness / Mathf.Sqrt((float)slopes);
            for (int i = 0; i < _h0.Length; i++) _h0[i] *= scale;
        }

        /// <summary>The surface at a moment. May run on another thread, one call at a time.</summary>
        public void Update(float time)
        {
            Spectrum(time);
            Transform(_re0, _im0);
            Transform(_re1, _im1);
            for (int y = 0, i = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++, i++)
                {
                    float sign = (x + y & 1) != 0 ? -1f : 1f;
                    _dz[i] = _re0[i] * sign;
                    _dx[i] = _im0[i] * sign * _choppy;
                    _dy[i] = _re1[i] * sign * _choppy;
                }
            }
            Gradients();
        }

        /// <summary>H(0) to H(t). Height and sideways shift share one complex field: both are real after the transform.</summary>
        private void Spectrum(float time)
        {
            int side = Size + 1;
            for (int y = 0, i = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++, i++)
                {
                    int at = y * side + x;
                    Vector2 a = _h0[at], b = _h0[(Size - y) * side + Size - x];
                    float phase = _omega[at] * time, sin = Mathf.Sin(phase), cos = Mathf.Cos(phase);
                    float hx = (a.x + b.x) * cos - (a.y + b.y) * sin, hy = (a.x - b.x) * sin + (a.y - b.y) * cos;
                    float kx = x - Size * 0.5f, ky = y - Size * 0.5f, square = kx * kx + ky * ky, over = square > 1e-12f ? 1f / Mathf.Sqrt(square) : 0f;
                    kx *= over;
                    ky *= over;
                    _re0[i] = hx + hx * kx; // ht.x - dt_x.y with dt_x = (ht.y kx, -ht.x kx)
                    _im0[i] = hy + hy * kx;
                    _re1[i] = hy * ky;
                    _im1[i] = -hx * ky;
                }
            }
        }

        private void Gradients()
        {
            int mask = Size - 1;
            float grid = Size / PatchLength;
            for (int y = 0, i = 0; y < Size; y++)
            {
                int back = (y - 1 & mask) * Size, front = (y + 1 & mask) * Size, row = y * Size;
                for (int x = 0; x < Size; x++, i++)
                {
                    int left = row + (x - 1 & mask), right = row + (x + 1 & mask);
                    float slopeX = (_dz[right] - _dz[left]) * 0.5f * grid, slopeY = (_dz[front + x] - _dz[back + x]) * 0.5f * grid;
                    float xx = (_dx[right] - _dx[left]) * _choppy * grid, xy = (_dy[right] - _dy[left]) * _choppy * grid;
                    float yx = (_dx[front + x] - _dx[back + x]) * _choppy * grid, yy = (_dy[front + x] - _dy[back + x]) * _choppy * grid;
                    float jacobian = (1f + xx) * (1f + yy) - xy * yx;
                    Output[i] = new Vector4(slopeX, slopeY, Mathf.Max(1f - jacobian, 0f), _dz[i]);
                }
            }
        }

        private static float Phillips(Vector2 k, Vector2 wind, float speed, float against)
        {
            float l = speed * speed / Gravity, w = l / 1000f; // largest wave; far smaller ones are damped out
            float square = k.x * k.x + k.y * k.y, along = k.x * wind.x + k.y * wind.y;
            float phillips = Mathf.Exp(-1f / (l * l * square)) / (square * square * square) * (along * along);
            if (along < 0f) phillips *= against;
            return phillips * Mathf.Exp(-square * w * w);
        }

        private static float Gauss(System.Random random)
        {
            float u1 = Mathf.Max(1e-6f, (float)random.NextDouble()), u2 = (float)random.NextDouble();
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        // ------------------------------------------------------------------ Fourier transform

        private void Transform(float[] re, float[] im)
        {
            for (int y = 0; y < Size; y++) Line(re, im, y * Size, 1);
            for (int x = 0; x < Size; x++) Line(re, im, x, Size);
        }

        private void Line(float[] re, float[] im, int first, int stride)
        {
            for (int i = 0, j = 0; i < Size; i++)
            {
                _rowRe[j] = re[first + i * stride];
                _rowIm[j] = im[first + i * stride];
                int bit = Size >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j |= bit;
            }
            for (int half = 1; half < Size; half <<= 1)
            {
                int step = Size / (half * 2);
                for (int start = 0; start < Size; start += half * 2)
                {
                    for (int k = 0; k < half; k++)
                    {
                        float c = _cos[k * step], s = _sin[k * step];
                        int a = start + k, b = a + half;
                        float r = _rowRe[b] * c - _rowIm[b] * s, m = _rowRe[b] * s + _rowIm[b] * c;
                        _rowRe[b] = _rowRe[a] - r;
                        _rowIm[b] = _rowIm[a] - m;
                        _rowRe[a] += r;
                        _rowIm[a] += m;
                    }
                }
            }
            for (int i = 0; i < Size; i++)
            {
                re[first + i * stride] = _rowRe[i];
                im[first + i * stride] = _rowIm[i];
            }
        }
    }
}
