using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Arcade flight model for a jet, tuned for WASD-only flying.
    /// - W/S pitches the nose, A/D banks the jet: it holds the bank and turns by itself,
    ///   releasing A/D rolls back to level flight.
    /// - Climb bleeds speed, dives gain speed.
    /// - Velocity follows the nose with a slight lag; below stall speed the jet sinks.
    /// - Pitch/roll/yaw authority scales with speed.
    ///
    /// Attitude is driven directly from explicit heading / pitch / roll state instead of
    /// physics torques or horizon feedback. That keeps rolling, banking and looping fully
    /// decoupled, so the jet can never start spinning on its own.
    /// &lt;/summary&gt;
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetFlightModel : MonoBehaviour
    {
        [Header("Reference")]
        [SerializeField] private JetInputReader input;

        [Header("Speed (m/s)")]
        [Tooltip("Level top speed at full throttle without afterburner.")]
        [SerializeField] private float topSpeed = 340f;
        [Tooltip("Thrust acceleration at zero throttle.")]
        [SerializeField] private float minThrustAcceleration = 2.5f;
        [Tooltip("Thrust acceleration at full throttle.")]
        [SerializeField] private float maxThrustAcceleration = 36f;
        [SerializeField] private float afterburnerAcceleration = 18f;
        [Tooltip("0 = gravity does not change speed, 1 = full energy exchange (climb costs speed, dive gains speed).")]
        [SerializeField, Range(0f, 1f)] private float gravityInfluence = 0.7f;
        [Tooltip("Below this forward speed the jet loses authority and starts to sink.")]
        [SerializeField] private float stallSpeed = 80f;
        [SerializeField] private float stallSinkFactor = 1f;

        [Header("Handling")]
        [Tooltip("Pitch rate at full deflection and full speed (deg/s).")]
        [SerializeField] private float pitchRate = 80f;
        [Tooltip("Direct yaw rate from the gamepad's right stick (deg/s at full speed).")]
        [SerializeField] private float yawRate = 25f;
        [Tooltip("Bank angle commanded by holding A or D (degrees).")]
        [SerializeField, Range(10f, 80f)] private float maxBankAngle = 60f;
        [Tooltip("Maximum roll rate used to reach the commanded bank angle (deg/s).")]
        [SerializeField] private float maxRollRate = 130f;
        [Tooltip("How aggressively the jet rolls toward the commanded bank angle.")]
        [SerializeField] private float bankRollGain = 6.5f;
        [Tooltip("Fraction of control authority that remains at zero speed.")]
        [SerializeField, Range(0f, 1f)] private float lowSpeedAuthority = 0.2f;
        [Tooltip("Speed at which full control authority is reached.")]
        [SerializeField] private float fullAuthoritySpeed = 130f;
        [Tooltip("How quickly the commanded rotation rates are reached (higher = snappier).")]
        [SerializeField] private float rotationResponse = 10f;

        [Header("Assists")]
        [Tooltip("Turn rate at 60 degrees of bank (deg/s), so banking with A/D turns the jet.")]
        [SerializeField] private float bankToTurnRate = 55f;
        [Tooltip("How quickly the velocity vector swings behind the nose (per second).")]
        [SerializeField] private float velocityAlignRate = 7f;

        /// <summary>Forward speed in m/s along the flight path.&lt;/summary&gt;
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public bool IsStalling => ForwardSpeed > 1f && ForwardSpeed < stallSpeed;
        public float Altitude => transform.position.y;
        public float Throttle => input != null ? input.Throttle : 0f;
        public bool AfterburnerActive { get; private set; }
        public float ForwardAcceleration { get; private set; }
        /// <summary>Bank angle in degrees, positive = right wing down.&lt;/summary&gt;
        public float BankAngle { get; private set; }
        /// <summary>Pitch angle in degrees, positive = nose up.&lt;/summary&gt;
        public float PitchAngle => Mathf.DeltaAngle(0f, _pitch);

        private Rigidbody _rb;
        private float _dragCoefficient;

        // Attitude state in degrees.
        private float _heading;
        private float _pitch;
        private float _roll;

        // Smoothed rotation rates in deg/s.
        private float _pitchRateNow;
        private float _rollRateNow;
        private float _yawRateNow;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            _dragCoefficient = maxThrustAcceleration / Mathf.Pow(Mathf.Max(1f, topSpeed), 2f);

            // Start from whatever pose the object has in the scene.
            Vector3 fwd = transform.forward;
            _heading = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            _pitch = 0f;
            _roll = 0f;
        }

        private void ConfigureRigidbody()
        {
            _rb.useGravity = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.angularVelocity = Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (input == null) return;
            float dt = Time.fixedDeltaTime;

            // --- Rotation rates -------------------------------------------------
            float authority = Mathf.Lerp(lowSpeedAuthority, 1f, Mathf.Clamp01(ForwardSpeed / Mathf.Max(1f, fullAuthoritySpeed)));

            float pitchTarget = input.Pitch * pitchRate * authority;

            // A/D commands a bank angle (A = left, D = right); no input commands wings level.
            float rollTarget = Mathf.Clamp((input.Roll * maxBankAngle - _roll) * bankRollGain, -maxRollRate, maxRollRate) * authority;

            // Banking turns the jet. Fades out when the nose points steeply up or down,
            // so loops and vertical climbs stay straight.
            float turnFactor = Mathf.Clamp01((Mathf.Cos(_pitch * Mathf.Deg2Rad) - 0.2f) / 0.6f);
            float bankToTurn = Mathf.Sin(_roll * Mathf.Deg2Rad) * bankToTurnRate * turnFactor;
            float yawTarget = (input.Yaw * yawRate + bankToTurn) * authority;

            float response = 1f - Mathf.Exp(-rotationResponse * dt);
            _pitchRateNow = Mathf.Lerp(_pitchRateNow, pitchTarget, response);
            _rollRateNow = Mathf.Lerp(_rollRateNow, rollTarget, response);
            _yawRateNow = Mathf.Lerp(_yawRateNow, yawTarget, response);

            _pitch += _pitchRateNow * dt;
            _roll += _rollRateNow * dt;
            _heading += _yawRateNow * dt;

            // Heading around world up, then pitch around the right axis, then bank around forward.
            Quaternion targetRotation = Quaternion.Euler(0f, _heading, 0f) *
                                        Quaternion.Euler(-_pitch, 0f, 0f) *
                                        Quaternion.Euler(0f, 0f, -_roll);
            Vector3 forward = targetRotation * Vector3.forward;

            // --- Thrust, drag and gravity along the nose -------------------------
            float throttle = input.Throttle;
            AfterburnerActive = input.Afterburner;

            float thrustAccel = Mathf.Lerp(minThrustAcceleration, maxThrustAcceleration, throttle);
            if (AfterburnerActive) thrustAccel += afterburnerAcceleration;

            float dragAccel = ForwardSpeed * ForwardSpeed * _dragCoefficient;
            float gravityAlongNose = -9.81f * forward.y * gravityInfluence;
            ForwardAcceleration = thrustAccel - dragAccel + gravityAlongNose;
            float speed = Mathf.Max(0f, ForwardSpeed + ForwardAcceleration * dt);

            // --- Velocity follows the nose ---------------------------------------
            // Only the direction is steered; the speed magnitude is kept, so turning
            // and looping does not bleed energy (climbing and diving still do).
            float newAuthority = Mathf.Lerp(lowSpeedAuthority, 1f, Mathf.Clamp01(speed / Mathf.Max(1f, fullAuthoritySpeed)));

            Vector3 velocity = _rb.linearVelocity;
            Vector3 direction = velocity.sqrMagnitude > 0.01f ? velocity.normalized : forward;
            float align = 1f - Mathf.Exp(-velocityAlignRate * newAuthority * dt);
            direction = Vector3.Slerp(direction, forward, align).normalized;

            Vector3 newVelocity = direction * speed;

            // Not enough speed: the nose points where you want, the jet sinks anyway.
            float stall = 1f - Mathf.Clamp01(speed / Mathf.Max(1f, stallSpeed));
            if (stall > 0f) newVelocity += Vector3.down * (9.81f * stall * stallSinkFactor * dt);

            // Rotation is fully driven by the state above; discard any physics spin
            // (collisions) so it can never feed back into the attitude.
            _rb.angularVelocity = Vector3.zero;
            _rb.MoveRotation(targetRotation);
            _rb.linearVelocity = newVelocity;

            ForwardSpeed = speed;
            BankAngle = _roll;
        }

        /// <summary>Hard-set position, heading and speed (used for spawning and respawning).&lt;/summary&gt;
        public void Teleport(Vector3 position, Quaternion rotation, float startSpeed)
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
                ConfigureRigidbody();
                _dragCoefficient = maxThrustAcceleration / Mathf.Pow(Mathf.Max(1f, topSpeed), 2f);
            }

            Vector3 fwd = rotation * Vector3.forward;
            _heading = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            _pitch = 0f;
            _roll = 0f;
            _pitchRateNow = 0f;
            _rollRateNow = 0f;
            _yawRateNow = 0f;

            Quaternion levelRotation = Quaternion.Euler(0f, _heading, 0f);
            transform.SetPositionAndRotation(position, levelRotation);
            _rb.position = position;
            _rb.rotation = levelRotation;
            _rb.linearVelocity = levelRotation * Vector3.forward * startSpeed;
            _rb.angularVelocity = Vector3.zero;

            ForwardSpeed = startSpeed;
            ForwardAcceleration = 0f;
            BankAngle = 0f;
            AfterburnerActive = false;
            Physics.SyncTransforms();
        }

        private void OnValidate()
        {
            topSpeed = Mathf.Max(10f, topSpeed);
            maxThrustAcceleration = Mathf.Max(1f, maxThrustAcceleration);
            pitchRate = Mathf.Max(1f, pitchRate);
            yawRate = Mathf.Max(1f, yawRate);
            maxRollRate = Mathf.Max(1f, maxRollRate);
            fullAuthoritySpeed = Mathf.Max(1f, fullAuthoritySpeed);
            stallSpeed = Mathf.Max(1f, stallSpeed);
            if (input == null) input = GetComponent<JetInputReader>();
        }
    }
}
