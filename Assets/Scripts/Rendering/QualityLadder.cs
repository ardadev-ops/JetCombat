namespace JetWars.Rendering
{
    /// <summary>The rendering choices that a frame budget allows, without Unity types.</summary>
    public readonly struct QualityDecision
    {
        public readonly float RenderScale;
        public readonly CloudLevel Clouds;
        public readonly bool Ssao;
        public readonly bool MotionBlur;
        public readonly bool Shadows;
        /// <summary>The second view of the world for the water.</summary>
        public readonly bool Mirror;

        public QualityDecision(float scale, CloudLevel clouds, bool ssao, bool blur, bool shadows, bool mirror)
        {
            RenderScale = scale;
            Clouds = clouds;
            Ssao = ssao;
            MotionBlur = blur;
            Shadows = shadows;
            Mirror = mirror;
        }
    }

    /// <summary>
    /// Spends the frame budget in order of least visible loss: render scale first (the temporal
    /// upscaler hides most of it), then motion blur and reflections in the water, ambient occlusion, cloud detail and finally
    /// sun shadows. Restores quality only after sustained headroom, so the picture does not flicker.
    /// </summary>
    public sealed class QualityLadder
    {
        public const int MaxTier = 5;
        private const float ScaleStep = 0.05f;
        private const int GoodWindowsNeeded = 3;

        private float _scale;
        private int _tier;
        private int _goodWindows;

        public QualityLadder(float startScale) { _scale = startScale; }
        public int Tier => _tier;
        public float Scale => _scale;

        /// <summary>
        /// One measurement window. gpuMs is the work of the graphics card, or 0 where the platform does
        /// not tell it; then the frame time decides. With a known gpuMs the frame time is ignored: VSync
        /// or a busy processor make frames long as well, and a worse picture would not help against that.
        /// </summary>
        public QualityDecision Decide(float frameMs, float gpuMs, float targetMs,
            float minScale, float maxScale, CloudLevel cloudCeiling, bool motionBlurAllowed)
        {
            float load = gpuMs > 0f ? gpuMs : frameMs;
            if (load > targetMs * 1.02f)
            {
                _goodWindows = 0;
                if (_scale > minScale + 0.001f) _scale = System.Math.Max(minScale, _scale - ScaleStep);
                else if (_tier < MaxTier) _tier++;
            }
            else if (load < targetMs * 0.89f)
            {
                _goodWindows++;
                if (_goodWindows >= GoodWindowsNeeded)
                {
                    _goodWindows = 0;
                    if (_tier > 0) _tier--;
                    else if (_scale < maxScale - 0.001f) _scale = System.Math.Min(maxScale, _scale + ScaleStep);
                }
            }
            else _goodWindows = 0;

            return Decision(cloudCeiling, motionBlurAllowed);
        }

        public QualityDecision Decision(CloudLevel cloudCeiling, bool motionBlurAllowed)
        {
            CloudLevel clouds = _tier >= 4 ? CloudLevel.Low
                : _tier >= 3 ? CloudLevel.Medium
                : cloudCeiling;
            return new QualityDecision(_scale, clouds,
                ssao: _tier < 2,
                blur: _tier < 1 && motionBlurAllowed,
                shadows: _tier < 5,
                mirror: _tier < 1);
        }
    }
}
