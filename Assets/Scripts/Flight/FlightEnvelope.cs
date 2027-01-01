using System;
using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// What the airframe can do at a given speed: how hard it can pull, how fast that turns it and
    /// what it costs. Pure rules without scene access, so they can be tested.
    ///
    /// The load limit over speed is the classic V-n diagram. Below the corner speed the wing cannot
    /// lift more, above it the airframe (and the pilot) must not take more. A level turn with load n
    /// at speed v turns with g * sqrt(n² - 1) / v, so the corner speed turns fastest.
    /// </summary>
    [Serializable]
    public sealed class FlightEnvelope
    {
        public const float Gravity = 9.81f;
        // Keeps a little nose authority when the wing carries next to nothing.
        private const float MinimumRate = 3f;
        // From here on energy, mass and stall rules apply in full. Below they fade out, so 0 is the old jet.
        private const float FullPhysicsAt = 0.25f;

        [Tooltip("0 = old arcade turning at any speed, 1 = physically correct turn rates. In between both are blended.")]
        [SerializeField, Range(0f, 1f)] private float turnRealism = 0.35f;
        [Tooltip("Largest load the jet can pull (g) over speed (m/s). The speed where the curve reaches its top is the best turning speed.")]
        [SerializeField] private AnimationCurve loadLimit = DefaultLoadLimit();
        [Tooltip("Commanded rotation (deg/s) that counts as a full pull. Turning with A/D alone uses about three quarters of it.")]
        [SerializeField, Min(10f)] private float fullPullRate = 110f;

        [Header("Energy")]
        [Tooltip("Speed loss of a hard turn. Grows with the square of the load and is higher at low speed.")]
        [SerializeField, Min(0f)] private float turnDrag = 0.65f;
        [Tooltip("Extra braking (m/s²) while pulling fully with the airbrake out. Held too long it ends in a stall.")]
        [SerializeField, Min(0f)] private float brakeTurnDrag = 60f;

        [Header("Mass")]
        [Tooltip("How quickly the flight path follows the nose at the best turning speed (per second). Lower = heavier.")]
        [SerializeField, Min(0.5f)] private float pathResponse = 4.5f;

        [Header("Stall")]
        [Tooltip("Shaking and warning start below this speed (m/s).")]
        [SerializeField] private float stallWarningSpeed = 108f;
        [Tooltip("A stalled jet flies again above this speed (m/s).")]
        [SerializeField] private float stallRecoverySpeed = 96f;
        [Tooltip("How fast the nose drops in a stall (deg/s).")]
        [SerializeField, Min(0f)] private float stallNoseRate = 35f;

        [NonSerialized] private float _cornerSpeed;

        public float TurnRealism
        {
            get => turnRealism;
            set => turnRealism = Mathf.Clamp01(value);
        }

        /// <summary>0 = old rules, 1 = energy, mass and stall rules in full.</summary>
        public float Physics => Mathf.Clamp01(turnRealism / FullPhysicsAt);
        public float FullPullRate => fullPullRate;
        public float StallRecoverySpeed => stallRecoverySpeed;
        public float StallNoseRate => stallNoseRate * Physics;

        /// <summary>Speed with the highest turn rate (m/s).</summary>
        public float CornerSpeed
        {
            get
            {
                if (_cornerSpeed > 0f) return _cornerSpeed;
                float best = 0f;
                for (float speed = 50f; speed <= 600f; speed += 2f)
                {
                    float rate = RealTurnRate(speed);
                    if (rate <= best) continue;
                    best = rate;
                    _cornerSpeed = speed;
                }
                return _cornerSpeed;
            }
        }

        /// <summary>Forgets derived values after an edit in the Inspector.</summary>
        public void Refresh()
        {
            _cornerSpeed = 0f;
        }

        private static AnimationCurve DefaultLoadLimit()
        {
            // (v / 80)² up to 9 g: lift grows with the square of the speed and carries exactly 1 g at 80 m/s.
            return new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f), new Keyframe(80f, 1f, 0.025f, 0.025f),
                new Keyframe(160f, 4f, 0.05f, 0.05f), new Keyframe(240f, 9f, 0.075f, 0f), new Keyframe(600f, 9f, 0f, 0f));
        }

        public float LoadLimit(float speed)
        {
            return Mathf.Max(0f, loadLimit.Evaluate(speed));
        }

        /// <summary>Turn rate (deg/s) of a level turn with a given load.</summary>
        public static float LevelTurnRate(float load, float speed)
        {
            return Gravity * Mathf.Sqrt(Mathf.Max(0f, load * load - 1f)) / Mathf.Max(1f, speed) * Mathf.Rad2Deg;
        }

        /// <summary>Radius (m) flown at a speed with a turn rate in deg/s.</summary>
        public static float TurnRadius(float speed, float rate)
        {
            return speed / Mathf.Max(0.001f, rate * Mathf.Deg2Rad);
        }

        /// <summary>Best turn rate a real airframe with this load limit reaches (deg/s).</summary>
        public float RealTurnRate(float speed)
        {
            return Mathf.Max(MinimumRate, LevelTurnRate(LoadLimit(speed), speed));
        }

        /// <summary>
        /// Share of the commanded rotation the jet delivers. Blends by ratio instead of by sum:
        /// halfway between 80 and 20 deg/s is 40, so the speed matters along the whole slider.
        /// </summary>
        public float RateScale(float speed, float authority)
        {
            return Mathf.Pow(authority, 1f - turnRealism) * Mathf.Pow(RealTurnRate(speed) / fullPullRate, turnRealism);
        }

        /// <summary>
        /// How many times tighter the jet turns than a real one could. The G display divides by this,
        /// so a full pull shows what it would show in reality (9 g) instead of 30 g.
        /// </summary>
        public float ArcadeFactor(float speed, float authority)
        {
            return Mathf.Max(1f, RateScale(speed, authority) * fullPullRate / RealTurnRate(speed));
        }

        /// <summary>G limiter: pitch and yaw together never exceed a full pull.</summary>
        public void LimitPull(ref float pitchRate, ref float yawRate, float scale)
        {
            float limit = fullPullRate * scale;
            float pull = Mathf.Sqrt(pitchRate * pitchRate + yawRate * yawRate);
            if (pull <= limit || pull <= 0f) return;
            float factor = Mathf.Lerp(1f, limit / pull, Physics);
            pitchRate *= factor;
            yawRate *= factor;
        }

        /// <summary>Airbrake turn bonus; physics knows none, so it fades out towards full realism.</summary>
        public float BrakeBoost(float boost)
        {
            return Mathf.Lerp(boost, 1f, turnRealism * turnRealism);
        }

        /// <summary>Speed loss (m/s²) of pulling a load. Induced drag grows with n² and falls with v².</summary>
        public float TurnDrag(float load, float speed)
        {
            float slow = CornerSpeed / Mathf.Max(40f, speed);
            return turnDrag * Mathf.Max(0f, load * load - 1f) * slow * slow;
        }

        /// <summary>Extra speed loss (m/s²) of a hard turn with the airbrake out.</summary>
        public float BrakeTurnDrag(float pull01, float speed)
        {
            return brakeTurnDrag * Mathf.Clamp01(pull01) * Mathf.Clamp01((speed - 50f) / 20f) * Physics;
        }

        /// <summary>How fast the flight path follows the nose (per second). More air over the wing, quicker answer.</summary>
        public float PathResponse(float speed, float oldResponse)
        {
            return Mathf.Lerp(oldResponse, pathResponse * Mathf.Clamp(speed / CornerSpeed, 0.6f, 1.4f), Physics);
        }

        /// <summary>0 = plenty of speed, 1 = about to stall.</summary>
        public float StallWarning(float speed, float stallSpeed)
        {
            return Mathf.Clamp01((stallWarningSpeed - speed) / Mathf.Max(1f, stallWarningSpeed - stallSpeed)) * Physics;
        }

        /// <summary>Shaking of the airframe close to what the wing can take.</summary>
        public float Buffet(float load, float speed, float stallSpeed)
        {
            float used = load / Mathf.Max(1f, LoadLimit(speed));
            return Mathf.Max(StallWarning(speed, stallSpeed), Mathf.Clamp01((used - 0.85f) / 0.3f) * Physics);
        }
    }
}
