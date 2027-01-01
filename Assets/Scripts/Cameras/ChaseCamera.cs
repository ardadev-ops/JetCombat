using JetWars.Flight;
using UnityEngine;

namespace JetWars.Cameras
{
    /// <summary>
    /// Third-person chase camera for the jet. Follows with a little lag, only
    /// partially rolls with the aircraft and widens the field of view with speed.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Rigidbody targetBody;

        [Header("Rig")]
        [Tooltip("Camera offset in the jet's local space (x = right, y = up, z = forward).")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 5.2f, -18.5f);
        [Tooltip("How far in front of the jet the camera looks (metres).")]
        [SerializeField] private float lookAhead = 80f;

        [Header("Smoothing")]
        [SerializeField] private float positionSmoothTime = 0.09f;
        [Tooltip("How quickly the camera rotation catches up (higher = tighter).")]
        [SerializeField] private float rotationSharpness = 14f;
        [Tooltip("0 = camera stays perfectly level, 1 = camera rolls fully with the jet.")]
        [SerializeField, Range(0f, 1f)] private float rollFollow = 0.25f;

        [Header("Field of view")]
        [SerializeField] private float baseFov = 64f;
        [Tooltip("Field of view while the aim button (right mouse / LT) is held.")]
        [SerializeField] private float aimFov = 36f;
        [Tooltip("Extra degrees of FOV per m/s of speed.")]
        [SerializeField] private float fovPerSpeed = 0.03f;
        [SerializeField] private float maxSpeedForFov = 500f;
        [Tooltip("Extra degrees of FOV while the afterburner is lit (not while aiming).")]
        [SerializeField, Range(0f, 15f)] private float afterburnerFov = 5f;
        [SerializeField] private float fovSharpness = 6f;

        [Header("G-force")]
        [Tooltip("Fraction the field of view narrows at high G (0 = off). Gives a light tunnel-vision feel in hard turns.")]
        [SerializeField, Range(0f, 0.25f)] private float highGFovNarrowing = 0f;
        [Tooltip("Additional FOV narrowing at full G-blackout (0 = off).")]
        [SerializeField, Range(0f, 0.25f)] private float blackoutFovNarrowing = 0f;

        [Header("Weapon recoil")]
        [Tooltip("Backwards/upwards camera kick per cannon shot (metres).")]
        [SerializeField, Min(0f)] private float recoilKick = 0.1f;
        [Tooltip("Small pitch kick per shot (degrees).")]
        [SerializeField, Min(0f)] private float recoilPitch = 0.12f;
        [Tooltip("How quickly the recoil settles (per second).")]
        [SerializeField, Min(1f)] private float recoilRecovery = 14f;
        [Tooltip("Cap on accumulated recoil while firing continuously.")]
        [SerializeField, Range(0.2f, 3f)] private float recoilMax = 1.2f;

        [Tooltip("How far the airframe shakes while the cannon fires (metres). Moves the jet in the picture, not the aim.")]
        [SerializeField, Range(0f, 0.3f)] private float gunVibration = 0.1f;

        [Header("Acceleration")]
        [Tooltip("Metres the jet pulls ahead per m/s² of acceleration; braking brings it closer.")]
        [SerializeField, Range(0f, 0.15f)] private float accelerationLag = 0.045f;
        [SerializeField, Range(0f, 4f)] private float maxAccelerationLag = 2f;
        [Tooltip("Fine shaking of the jet in the picture while the afterburner is lit (metres).")]
        [SerializeField, Range(0f, 0.1f)] private float burnerVibration = 0.02f;

        [Tooltip("Shaking of the jet in the picture close to a stall or the G limit (metres). Does not move the aim.")]
        [SerializeField, Range(0f, 0.3f)] private float buffetVibration = 0.07f;

        private Camera _camera;
        private JetInputReader _input;
        private JetFlightModel _flight;
        private Vector3 _smoothedOffset;
        private Vector3 _offsetVelocity;
        private Quaternion _smoothedRotation = Quaternion.identity;
        private float _recoil;
        private float _recoilImpulse;
        private float _lastSpeed;
        private float _lag;
        private readonly BlastShake _blast = new BlastShake();

        public Transform Target => target;
        /// <summary>How far the settled camera looks below the jet's nose direction (degrees).</summary>
        public float DownAngle => Mathf.Atan2(offset.y, lookAhead - offset.z) * Mathf.Rad2Deg;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetBody = newTarget != null ? newTarget.GetComponent<Rigidbody>() : null;
            _input = newTarget != null ? newTarget.GetComponent<JetInputReader>() : null;
            _flight = newTarget != null ? newTarget.GetComponent<JetFlightModel>() : null;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (target != null && targetBody == null) targetBody = target.GetComponent<Rigidbody>();
            if (target != null && _input == null) _input = target.GetComponent<JetInputReader>();
            if (target != null && _flight == null) _flight = target.GetComponent<JetFlightModel>();
        }

        private void Start()
        {
            SnapToTarget();
        }

        /// <summary>Adds a short camera kick when the cannon fires.</summary>
        public void AddRecoil(float strength = 1f)
        {
            _recoil = Mathf.Min(recoilMax, _recoil + Mathf.Max(0f, strength));
        }

        /// <summary>A close explosion, 0..1. Moves and rolls the picture, never the direction of view.</summary>
        public void AddBlast(float shock, Vector3 away)
        {
            _blast.Add(shock, away);
        }

        /// <summary>Metres of trembling in hot, torn air this frame. Does not move the aim.</summary>
        public float Tremble { get; set; }

        /// <summary>Jump straight to the ideal camera pose (after spawn/respawn).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            if (_camera == null) _camera = GetComponent<Camera>();
            _recoil = 0f;
            _recoilImpulse = 0f;
            _lag = 0f;
            _blast.Clear();
            _lastSpeed = targetBody != null ? targetBody.linearVelocity.magnitude : 0f;

            _smoothedOffset = IdealOffset();
            _offsetVelocity = Vector3.zero;
            transform.position = target.position + _smoothedOffset;

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            _smoothedRotation = Quaternion.LookRotation(lookAt - transform.position, up);
            transform.rotation = _smoothedRotation;

            _camera.fieldOfView = baseFov;
        }

        /// <summary>The jet leaps ahead under thrust and drops back under the brake, slowly enough to feel like mass.</summary>
        private float AccelerationLag(float dt)
        {
            if (targetBody == null) return 0f;
            float speed = targetBody.linearVelocity.magnitude;
            float acceleration = (speed - _lastSpeed) / dt;
            _lastSpeed = speed;
            // A respawn or a crash is a jump in speed, not an acceleration.
            if (Mathf.Abs(acceleration) > 400f) acceleration = 0f;
            float wanted = Mathf.Clamp(acceleration * accelerationLag, -maxAccelerationLag * 0.5f, maxAccelerationLag);
            _lag = Mathf.Lerp(_lag, wanted, 1f - Mathf.Exp(-2.5f * dt));
            return _lag;
        }

        /// <summary>Ideal camera offset from the jet, in world orientation.</summary>
        private Vector3 IdealOffset()
        {
            return target.TransformPoint(offset) - target.position;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Recoil decays smoothly; a fast attack on each shot and slower release give
            // a punchy kick without shaking the view apart at full fire rate.
            _recoil = Mathf.Max(0f, _recoil - recoilRecovery * dt);
            float kick = Mathf.Max(0f, _recoil - _recoilImpulse);
            _recoilImpulse = Mathf.Lerp(_recoilImpulse, _recoil, 1f - Mathf.Exp(-recoilRecovery * 1.6f * dt));
            float punch = Mathf.Max(kick, _recoil * 0.35f);

            // Smooth the offset, not the world position: otherwise the distance to the jet depends
            // on speed and frame time, and every hitch (e.g. an explosion) looks like a sudden zoom.
            _smoothedOffset = Vector3.SmoothDamp(_smoothedOffset, IdealOffset(), ref _offsetVelocity, positionSmoothTime, Mathf.Infinity, dt);
            Vector3 smoothedPosition = target.position + _smoothedOffset;
            Vector3 recoilOffset = (-target.forward * 0.75f + target.up * 0.25f) * recoilKick * punch;
            float shake = gunVibration * Mathf.Clamp01(_recoil);
            if (_flight != null && _flight.AfterburnerActive) shake += burnerVibration;
            if (_flight != null) shake += buffetVibration * _flight.Buffet;
            shake += Tremble;
            _blast.Step(dt);
            float shakeTime = Time.time * 38f;
            Vector3 vibration = target.right * ((Mathf.PerlinNoise(shakeTime, 3.1f) - 0.5f) * 2f * shake)
                + target.up * ((Mathf.PerlinNoise(7.7f, shakeTime) - 0.5f) * 2f * shake);
            transform.position = smoothedPosition + recoilOffset + vibration + _blast.Offset - target.forward * AccelerationLag(dt);

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            Quaternion desiredRotation = Quaternion.LookRotation(lookAt - smoothedPosition, up);
            float rotationBlend = 1f - Mathf.Exp(-rotationSharpness * dt);
            Quaternion recoilRotation = Quaternion.Euler(-recoilPitch * punch, 0f, 0f);
            // Recoil sits on top of the smoothed pose. Feeding it back would add it up every frame
            // and push the view away from the target during sustained fire.
            _smoothedRotation = Quaternion.Slerp(_smoothedRotation, desiredRotation, rotationBlend);
            transform.rotation = _smoothedRotation * recoilRotation * Quaternion.Euler(0f, 0f, _blast.Roll);

            float speed = targetBody != null ? targetBody.linearVelocity.magnitude : 0f;
            float speedFov = Mathf.Clamp(speed, 0f, maxSpeedForFov) * fovPerSpeed;
            bool aiming = _input != null && _input.AimHeld;
            float targetFov = aiming ? aimFov + speedFov * 0.25f : baseFov + speedFov;

            if (!aiming && _flight != null && _flight.AfterburnerActive) targetFov += afterburnerFov;

            // Optional tunnel vision; off by default because it reads as an unwanted zoom.
            float gStress = _flight != null ? Mathf.Clamp01((_flight.GLoad - 4f) / 5f) : 0f;
            float blackout = _flight != null ? Mathf.Clamp01(_flight.GBlackout) : 0f;
            targetFov *= 1f - Mathf.Clamp01(gStress * highGFovNarrowing + blackout * blackoutFovNarrowing);

            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));
        }
    }
}
