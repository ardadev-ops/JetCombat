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
        [SerializeField] private Vector3 offset = new Vector3(0f, 4.5f, -17f);
        [Tooltip("How far in front of the jet the camera looks (metres).")]
        [SerializeField] private float lookAhead = 80f;

        [Header("Smoothing")]
        [SerializeField] private float positionSmoothTime = 0.16f;
        [Tooltip("How quickly the camera rotation catches up (higher = tighter).")]
        [SerializeField] private float rotationSharpness = 9f;
        [Tooltip("0 = camera stays perfectly level, 1 = camera rolls fully with the jet.")]
        [SerializeField, Range(0f, 1f)] private float rollFollow = 0.3f;

        [Header("Field of view")]
        [SerializeField] private float baseFov = 60f;
        [Tooltip("Extra degrees of FOV per m/s of speed.")]
        [SerializeField] private float fovPerSpeed = 0.035f;
        [SerializeField] private float maxSpeedForFov = 600f;
        [SerializeField] private float fovSharpness = 4f;

        private Camera _camera;
        private Vector3 _smoothedPosition;
        private Vector3 _positionVelocity;

        public Transform Target => target;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetBody = newTarget != null ? newTarget.GetComponent<Rigidbody>() : null;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (target != null && targetBody == null) targetBody = target.GetComponent<Rigidbody>();
        }

        private void Start()
        {
            SnapToTarget();
        }

        /// <summary>Jump straight to the ideal camera pose (after spawn/respawn).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            if (_camera == null) _camera = GetComponent<Camera>();

            _smoothedPosition = IdealPosition();
            _positionVelocity = Vector3.zero;
            transform.position = _smoothedPosition;

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            transform.rotation = Quaternion.LookRotation(lookAt - transform.position, up);

            _camera.fieldOfView = baseFov;
        }

        /// <summary>
        /// Camera offset plus a velocity lead that cancels the steady-state lag of
        /// SmoothDamp, so the jet keeps the same size on screen at any speed.
        /// </summary>
        private Vector3 IdealPosition()
        {
            Vector3 position = target.TransformPoint(offset);
            if (targetBody != null) position += targetBody.linearVelocity * positionSmoothTime;
            return position;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 desiredPosition = IdealPosition();
            _smoothedPosition = Vector3.SmoothDamp(_smoothedPosition, desiredPosition, ref _positionVelocity, positionSmoothTime, Mathf.Infinity, dt);
            transform.position = _smoothedPosition;

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            Quaternion desiredRotation = Quaternion.LookRotation(lookAt - transform.position, up);
            float rotationBlend = 1f - Mathf.Exp(-rotationSharpness * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationBlend);

            float speed = targetBody != null ? targetBody.linearVelocity.magnitude : 0f;
            float targetFov = baseFov + Mathf.Clamp(speed, 0f, maxSpeedForFov) * fovPerSpeed;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));
        }
    }
}
