using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.Flight
{
    /// <summary>
    /// Reads the arcade control scheme:
    /// - W/S: pitch (W = nose down, S = nose up; press I to swap)
    /// - A/D: bank left/right; the jet turns by itself while banked
    /// - Shift: afterburner, R: reset, I: invert pitch
    /// - Left mouse button: fire, right mouse button: aim
    /// Throttle is automatic (spools up to 100%).
    /// Gamepad: left stick pitch/roll, right stick X yaw, RT fire, LT aim, RB afterburner, Start reset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JetInputReader : MonoBehaviour
    {
        [Header("Gamepad")]
        [SerializeField, Range(0f, 0.5f)] private float gamepadDeadzone = 0.12f;
        [SerializeField, Range(1f, 3f)] private float gamepadStickExponent = 1.5f;
        [SerializeField, Range(0f, 0.5f)] private float gamepadTriggerThreshold = 0.4f;

        [Header("Throttle")]
        [Tooltip("How fast the automatic throttle spools up to 100% (fraction per second).")]
        [SerializeField, Min(0.05f)] private float autoThrottleRate = 1.5f;
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0.5f;

        [Header("Options")]
        [Tooltip("When enabled, W / stick up makes the nose go up (arcade style) instead of down (joystick style).")]
        [SerializeField] private bool invertPitch;

        /// <summary>Nose up (+1) / nose down (-1).&lt;/summary&gt;
        public float Pitch { get; private set; }
        /// <summary>Bank right (+1) / bank left (-1).&lt;/summary&gt;
        public float Roll { get; private set; }
        /// <summary>Yaw right (+1) / yaw left (-1) - gamepad right stick only.&lt;/summary&gt;
        public float Yaw { get; private set; }
        /// <summary>Persistent throttle lever position 0..1, driven by the automatic throttle.&lt;/summary&gt;
        public float Throttle { get; private set; }
        public bool Afterburner { get; private set; }
        public bool FireHeld { get; private set; }
        public bool AimHeld { get; private set; }
        public bool InvertPitch => invertPitch;

        public event Action ResetRequested;
        public event Action InvertPitchToggled;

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
            bool afterburner = false;
            bool fire = false;
            bool aim = false;
            bool reset = false;
            bool invertPressed = false;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gp = Gamepad.current;

            // --- Keyboard ------------------------------------------------------
            if (kb != null)
            {
                // W / stick up = nose down, S / stick down = nose up (classic joystick layout).
                pitch += (kb.sKey.isPressed ? 1f : 0f) - (kb.wKey.isPressed ? 1f : 0f);
                roll += (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                afterburner |= kb.leftShiftKey.isPressed;

                if (kb.rKey.wasPressedThisFrame) reset = true;
                if (kb.iKey.wasPressedThisFrame) invertPressed = true;
            }

            // --- Mouse: only fire / aim, no flight input -----------------------
            if (mouse != null)
            {
                fire |= mouse.leftButton.isPressed;
                aim |= mouse.rightButton.isPressed;

                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                {
                    SetCursorLocked(true);
                }
            }

            // --- Gamepad -------------------------------------------------------
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 rs = gp.rightStick.ReadValue();

                roll += Shape(ApplyDeadzone(ls.x, gamepadDeadzone), gamepadStickExponent);
                pitch += -Shape(ApplyDeadzone(ls.y, gamepadDeadzone), gamepadStickExponent);
                yaw += Shape(ApplyDeadzone(rs.x, gamepadDeadzone), gamepadStickExponent);

                fire |= gp.rightTrigger.ReadValue() > gamepadTriggerThreshold;
                aim |= gp.leftTrigger.ReadValue() > gamepadTriggerThreshold;
                afterburner |= gp.rightShoulder.isPressed;

                if (gp.startButton.wasPressedThisFrame) reset = true;
            }

            if (invertPressed)
            {
                invertPitch = !invertPitch;
                InvertPitchToggled?.Invoke();
            }

            Throttle = Mathf.MoveTowards(Throttle, 1f, autoThrottleRate * dt);
            Afterburner = afterburner;
            FireHeld = fire;
            AimHeld = aim;
            Roll = Mathf.Clamp(roll, -1f, 1f);
            Pitch = Mathf.Clamp(pitch, -1f, 1f) * (invertPitch ? -1f : 1f);
            Yaw = Mathf.Clamp(yaw, -1f, 1f);

            if (reset) ResetRequested?.Invoke();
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

        private static float Shape(float value, float exponent)
        {
            return Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);
        }
    }
}
