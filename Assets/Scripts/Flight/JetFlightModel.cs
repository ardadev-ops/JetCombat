using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Arcade flight model for a jet.
    /// Design goals: always predictable, no physics tuning rabbit hole, still feels like a jet.
    /// - Climb bleeds speed, dives gain speed.
    /// - Velocity follows the nose with a slight lag; below stall speed the jet sinks.
    /// - Pitch/roll/yaw are rate commands with a speed-dependent authority.
    /// - Bank-to-turn assist and gentle auto-levelling make keyboard and gamepad flying easy.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetFlightModel : MonoBehaviour
    {
        [Header("Reference")]
        [SerializeField] private JetInputReader input;

        [Header("Speed (m/s)")]
        [Tooltip("Level top speed at full throttle without afterburner.")]
        [SerializeField] private float topSpeed = 400f;
        [SerializeField] private float minThrustAcceleration = 2.5f;
        [SerializeField] private float maxThrustAcceleration = 36f;
        [SerializeField] private float afterburnerAcceleration = 22f;
        [Tooltip("0 = gravity does not change speed, 1 = full energy exchange (climb costs speed, dive gains speed).")]
        [SerializeField, Range(0f, 1f)] private float gravityInfluence = 0.7f;
        [Tooltip("Below this forward speed the jet loses authority and starts to sink.")]
        [SerializeField] private float stallSpeed = 80f;
        [SerializeField] private float stallSinkFactor = 1f;

        [Header("Handling (deg/s at full speed)")]
        [SerializeField] private float pitchRate = 80f;
        [SerializeField] private float yawRate = 30f;
        [SerializeField] private float rollRate = 170f;
        [Tooltip("Fraction of control authority that remains at zero speed.")]
        [SerializeField, Range(0f, 1f)] private float lowSpeedAuthority = 0.2f;
        [Tooltip("Speed at which full control authority is reached.")]
        [SerializeField] private float fullAuthoritySpeed = 130f;
        [Tooltip("How quickly angular velocity follows the commanded rate.")]
        [SerializeField] private float rotationResponse = 10f;

        [Header("Assists")]
        [Tooltip("Extra yaw rate at 90 degrees of bank, so rolling and pulling turns the jet.")]
        [SerializeField] private float bankToTurnRate = 50f;
        [Tooltip("Roll rate back to level (at 90 deg bank) when no roll input is given. 0 = off.")]
        [SerializeField] private float autoLevelRate = 70f;
        [Tooltip("How quickly the velocity vector swings behind the nose (per second).")]
        [SerializeField] private float velocityAlignRate = 5f;

        /// <summary>Signed forward speed in m/s.</summary>
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public bool IsStalling => ForwardSpeed > 1f && ForwardSpeed < stallSpeed;
        public float Altitude => transform.position.y;
        public float Throttle => input != null ? input.Throttle : 0f;
        public bool AfterburnerActive { get; private set; }
        public float ForwardAcceleration { get; private set; }
        /// <summary>Bank angle in degrees, positive = right wing down.</summary>
        public float BankAngle { get; private set; }
        public float PitchAngle
        {
            get
            {
                float pitch = transform.eulerAngles.x;
                return pitch > 180f ? pitch - 360f : pitch;
            }
        }

        private Rigidbody _rb;
        private float _dragCoefficient;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            _dragCoefficient = maxThrustAcceleration / Mathf.Pow(Mathf.Max(1f, topSpeed), 2f);
        }

        private void ConfigureRigidbody()
        {
            _rb.useGravity = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.maxAngularVelocity = 20f;
        }

        private void FixedUpdate()
        {
            if (input == null) return;

            float dt = Time.fixedDeltaTime;
            Vector3 forward = transform.forward;
            Vector3 velocity = _rb.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, forward);

            // --- Thrust, drag and gravity along the nose ----------------------
            float throttle = input.Throttle;
            AfterburnerActive = input.Afterburner;

            float thrustAccel = Mathf.Lerp(minThrustAcceleration, maxThrustAcceleration, throttle);
            if (AfterburnerActive) thrustAccel += afterburnerAcceleration;

            float dragAccel = forwardSpeed * Mathf.Abs(forwardSpeed) * _dragCoefficient;
            float gravityAlongNose = -9.81f * forward.y * gravityInfluence;
            ForwardAcceleration = thrustAccel - dragAccel + gravityAlongNose;
            forwardSpeed = Mathf.Max(0f, forwardSpeed + ForwardAcceleration * dt);

            // --- Velocity follows the nose -------------------------------------
            float controlAuthority = Mathf.Lerp(lowSpeedAuthority, 1f, Mathf.Clamp01(forwardSpeed / Mathf.Max(1f, fullAuthoritySpeed)));

            Vector3 direction = velocity.sqrMagnitude > 1f ? velocity.normalized : forward;
            float align = 1f - Mathf.Exp(-velocityAlignRate * controlAuthority * dt);
            direction = Vector3.Slerp(direction, forward, align).normalized;

            Vector3 newVelocity = direction * forwardSpeed;

            // Not enough speed: the nose points where you want, the jet sinks anyway.
            float stall = 1f - Mathf.Clamp01(forwardSpeed / Mathf.Max(1f, stallSpeed));
            if (stall > 0f) newVelocity += Vector3.down * (9.81f * stall * stallSinkFactor * dt);

            _rb.linearVelocity = newVelocity;
            ForwardSpeed = forwardSpeed;

            // --- Rotation ------------------------------------------------------
            float bankSin = Vector3.Dot(transform.right, Vector3.up); // + when right wing is up (bank left)
            BankAngle = -Mathf.Asin(Mathf.Clamp(bankSin, -1f, 1f)) * Mathf.Rad2Deg; // + = right wing down

            float pitchCmd = input.Pitch;
            float yawCmd = input.Yaw;
            float rollCmd = input.Roll;

            float yawAssist = -bankSin * bankToTurnRate;

            float rollAssist = 0f;
            if (Mathf.Abs(rollCmd) < 0.05f && transform.up.y > 0.1f)
            {
                rollAssist = (BankAngle / 90f) * autoLevelRate;
            }

            // Unity axes: +X pitches the nose down, +Y yaws right, +Z rolls left.
            Vector3 localRate = new Vector3(
                -pitchCmd * pitchRate,
                yawCmd * yawRate + yawAssist,
                -rollCmd * rollRate + rollAssist) * controlAuthority;

            Vector3 targetAngularVelocity = transform.TransformDirection(localRate);
            float response = 1f - Mathf.Exp(-rotationResponse * dt);
            _rb.angularVelocity = Vector3.Lerp(_rb.angularVelocity, targetAngularVelocity, response);
        }

        /// <summary>Hard-set position, heading and speed (used for spawning and respawning).</summary>
        public void Teleport(Vector3 position, Quaternion rotation, float startSpeed)
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
                ConfigureRigidbody();
                _dragCoefficient = maxThrustAcceleration / Mathf.Pow(Mathf.Max(1f, topSpeed), 2f);
            }

            transform.SetPositionAndRotation(position, rotation);
            _rb.position = position;
            _rb.rotation = rotation;
            _rb.linearVelocity = rotation * Vector3.forward * startSpeed;
            _rb.angularVelocity = Vector3.zero;
            ForwardSpeed = startSpeed;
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
            rollRate = Mathf.Max(1f, rollRate);
            fullAuthoritySpeed = Mathf.Max(1f, fullAuthoritySpeed);
            stallSpeed = Mathf.Max(1f, stallSpeed);
            if (input == null) input = GetComponent<JetInputReader>();
        }
    }
}
