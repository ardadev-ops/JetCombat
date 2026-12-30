using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.Flight
{
    /// <summary>
    /// Reads flight controls from mouse/keyboard and gamepad and exposes them as one
    /// normalized control state (+Pitch = nose up, +Roll = roll right, +Yaw = yaw right).
    /// All devices can be used at the same time; inputs simply add up and are clamped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JetInputReader : MonoBehaviour
    {
        [Header("Mouse (sticky virtual stick)")]
        [Tooltip("How far (in pixels) the mouse has to travel from centre for full deflection.")]
        [SerializeField, Min(50f)] private float mousePixelsForFullDeflection = 260f;
        [SerializeField, Range(0f, 0.5f)] private float mouseStickDeadzone = 0.06f;

        [Header("Keyboard")]
        [SerializeField, Min(0.1f)] private float keyboardThrottleRate = 0.7f;

        [Header("Gamepad")]
        [SerializeField, Range(0f, 0.5f)] private float gamepadDeadzone = 0.12f;
        [SerializeField, Min(0.1f)] private float gamepadThrottleRate = 0.9f;
        [SerializeField, Range(1f, 3f)] private float gamepadStickExponent = 1.5f;

        [Header("Options")]
        [Tooltip("When enabled, pulling the mouse/stick back makes the nose go up (classic sim style).")]
        [SerializeField] private bool invertPitch;
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0.65f;

        /// <summary>Nose up (+1) / nose down (-1).</summary>
        public float Pitch { get; private set; }
        /// <summary>Roll right (+1) / roll left (-1).</summary>
        public float Roll { get; private set; }
        /// <summary>Yaw right (+1) / yaw left (-1).</summary>
        public float Yaw { get; private set; }
        /// <summary>Persistent throttle lever position 0..1.</summary>
        public float Throttle { get; private set; }
        public bool Afterburner { get; private set; }
        public bool InvertPitch => invertPitch;

        public event Action ResetRequested;
        public event Action InvertPitchToggled;

        private Vector2 _mouseStick;

        private void Awake()
        {
            Throttle = startThrottle;
        }

        private void OnEnable()
        {
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) SetCursorLocked(true);
        }

        private void Update()
        {
            ReadInput(Time.deltaTime);
        }

        private void ReadInput(float dt)
        {
            float pitch = 0f;
            float roll = 0f;
            float yaw = 0f;
            float throttleRate = 0f;
            bool afterburner = false;
            bool resetRequested = false;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gp = Gamepad.current;

            // --- Mouse: sticky virtual stick -----------------------------------
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _mouseStick += delta / Mathf.Max(50f, mousePixelsForFullDeflection);
                if (_mouseStick.sqrMagnitude > 1f) _mouseStick = _mouseStick.normalized;

                if (mouse.middleButton.wasPressedThisFrame) _mouseStick = Vector2.zero;
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);

                Vector2 stick = ApplyRadialDeadzone(_mouseStick, mouseStickDeadzone);
                roll += stick.x;
                pitch += stick.y;
            }

            // --- Keyboard ------------------------------------------------------
            if (kb != null)
            {
                if (kb.wKey.isPressed) throttleRate += keyboardThrottleRate;
                if (kb.sKey.isPressed) throttleRate -= keyboardThrottleRate;

                roll += (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                pitch += (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                yaw += (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);

                afterburner |= kb.leftShiftKey.isPressed;

                if (kb.cKey.wasPressedThisFrame) _mouseStick = Vector2.zero;
                if (kb.rKey.wasPressedThisFrame) resetRequested = true;
                if (kb.iKey.wasPressedThisFrame)
                {
                    invertPitch = !invertPitch;
                    InvertPitchToggled?.Invoke();
                }
            }

            // --- Gamepad -------------------------------------------------------
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 rs = gp.rightStick.ReadValue();

                roll += Shape(ApplyDeadzone(ls.x, gamepadDeadzone), gamepadStickExponent);
                pitch += Shape(ApplyDeadzone(ls.y, gamepadDeadzone), gamepadStickExponent);
                yaw += Shape(ApplyDeadzone(rs.x, gamepadDeadzone), gamepadStickExponent);

                float rt = ApplyDeadzone(gp.rightTrigger.ReadValue(), 0.05f);
                float lt = ApplyDeadzone(gp.leftTrigger.ReadValue(), 0.05f);
                throttleRate += (rt - lt) * gamepadThrottleRate;

                afterburner |= gp.rightShoulder.isPressed;

                if (gp.rightStickButton.wasPressedThisFrame) _mouseStick = Vector2.zero;
                if (gp.startButton.wasPressedThisFrame) resetRequested = true;
            }

            Throttle = Mathf.Clamp01(Throttle + throttleRate * dt);
            Afterburner = afterburner;
            Roll = Mathf.Clamp(roll, -1f, 1f);
            Pitch = Mathf.Clamp(pitch, -1f, 1f) * (invertPitch ? -1f : 1f);
            Yaw = Mathf.Clamp(yaw, -1f, 1f);

            if (resetRequested) ResetRequested?.Invoke();
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static float ApplyDeadzone(float value, float deadzone)
        {
            float magnitude = Mathf.Abs(value);
            if (magnitude <= deadzone) return 0f;
            return Mathf.Sign(value) * Mathf.InverseLerp(deadzone, 1f, magnitude);
        }

        private static Vector2 ApplyRadialDeadzone(Vector2 value, float deadzone)
        {
            float magnitude = value.magnitude;
            if (magnitude <= deadzone) return Vector2.zero;
            return value / magnitude * Mathf.InverseLerp(deadzone, 1f, magnitude);
        }

        private static float Shape(float value, float exponent)
        {
            return Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);
        }
    }
}
