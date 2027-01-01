using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.Flight
{
    /// <summary>
    /// Reads the arcade control scheme:
    /// - W/S: pitch (W = nose down, S = nose up; press I to swap)
    /// - A/D: bank left/right; the jet turns by itself while banked
    /// - Q/E: full 360-degree roll maneuver (barrel roll); a new roll
    ///   input or steering the other way interrupts it and returns to manual control
    /// - C: toggle bank assist / direct manual roll control
    /// - Shift: afterburner, X: airbrake, C: roll-style toggle, R: reset, I: invert pitch
    /// - Left mouse button: fire, right mouse button: aim, Space / F / middle mouse button: missile
    /// - B: atomic bomb
    /// Throttle is automatic (spools up to 100%).
    /// Gamepad: left stick pitch/roll, right stick X yaw, D-pad left/right roll,
    /// RT fire, LT aim, A missile, Y atomic bomb, RB afterburner, B airbrake, LB roll-style toggle, Start reset.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)] // read input before anything uses it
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

        [Header("Keyboard feel")]
        [Tooltip("Share of full deflection a key gives immediately. Short taps stay small corrections.")]
        [SerializeField, Range(0.1f, 1f)] private float keyStartDeflection = 0.42f;
        [Tooltip("Seconds of holding a key until full deflection.")]
        [SerializeField, Range(0.02f, 1f)] private float keyRampTime = 0.25f;

        /// <summary>Nose up (+1) / nose down (-1).&lt;/summary&gt;
        public float Pitch { get; private set; }
        /// <summary>Bank right (+1) / bank left (-1).&lt;/summary&gt;
        public float Roll { get; private set; }
        /// <summary>Yaw right (+1) / yaw left (-1) - gamepad right stick only.&lt;/summary&gt;
        public float Yaw { get; private set; }
        /// <summary>Persistent throttle lever position 0..1, driven by the automatic throttle.&lt;/summary&gt;
        public float Throttle { get; private set; }
        public bool Afterburner { get; private set; }
        /// <summary>Hold to bleed speed and tighten turns (airbrake).&lt;/summary&gt;
        public bool AirbrakeHeld { get; private set; }
        public bool FireHeld { get; private set; }
        public bool AimHeld { get; private set; }
        public bool InvertPitch => invertPitch;

        public event Action ResetRequested;
        public event Action InvertPitchToggled;
        public event Action RollModeToggled;

        private float _keyPitch;
        private float _keyRoll;
        private float _pendingRollRequest;
        private bool _pendingMissile, _pendingBomb;

        /// <summary>True once per missile button press.</summary>
        public bool ConsumeMissileRequest()
        {
            bool request = _pendingMissile;
            _pendingMissile = false;
            return request;
        }

        /// <summary>True once per bomb button press.</summary>
        public bool ConsumeBombRequest()
        {
            bool request = _pendingBomb;
            _pendingBomb = false;
            return request;
        }

        /// <summary>
        /// Returns a pending full-roll request (-1 left, +1 right, 0 none) and clears it.
        /// The request is latched until the flight model consumes it in FixedUpdate.
        /// &lt;/summary&gt;
        public float ConsumeRollRequest()
        {
            float request = _pendingRollRequest;
            _pendingRollRequest = 0f;
            return request;
        }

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
            _keyPitch = 0f;
            _keyRoll = 0f;
            _pendingRollRequest = 0f;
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
            bool airbrake = false;
            bool fire = false;
            bool aim = false;
            bool reset = false;
            bool invertPressed = false;
            bool rollModePressed = false;
            _pendingBomb = false;
            _pendingMissile = false; // a press only counts in its own frame
            float keyPitch = 0f;
            float keyRoll = 0f;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gp = Gamepad.current;

            // --- Keyboard ------------------------------------------------------
            if (kb != null)
            {
                // W / stick up = nose down, S / stick down = nose up (classic joystick layout).
                keyPitch = (kb.sKey.isPressed ? 1f : 0f) - (kb.wKey.isPressed ? 1f : 0f);
                keyRoll = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                afterburner |= kb.leftShiftKey.isPressed;
                airbrake |= kb.xKey.isPressed;

                if (kb.rKey.wasPressedThisFrame) reset = true;
                if (kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame) _pendingMissile = true;
                if (kb.bKey.wasPressedThisFrame) _pendingBomb = true;
                if (kb.iKey.wasPressedThisFrame) invertPressed = true;
                if (kb.cKey.wasPressedThisFrame) rollModePressed = true;

                // Roll maneuver: only Q/E, so quick A/D corrections never trigger a roll.
                if (kb.qKey.wasPressedThisFrame) _pendingRollRequest = -1f;
                if (kb.eKey.wasPressedThisFrame) _pendingRollRequest = 1f;
            }

            _keyPitch = ShapeKey(_keyPitch, keyPitch, dt);
            _keyRoll = ShapeKey(_keyRoll, keyRoll, dt);
            pitch += _keyPitch;
            roll += _keyRoll;

            // --- Mouse: only fire / aim, no flight input -----------------------
            if (mouse != null)
            {
                fire |= mouse.leftButton.isPressed;
                aim |= mouse.rightButton.isPressed;
                if (mouse.middleButton.wasPressedThisFrame) _pendingMissile = true;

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
                airbrake |= gp.bButton.isPressed;
                if (gp.aButton.wasPressedThisFrame) _pendingMissile = true;
                if (gp.yButton.wasPressedThisFrame) _pendingBomb = true;
                if (gp.leftShoulder.wasPressedThisFrame) rollModePressed = true;

                if (gp.dpad.left.wasPressedThisFrame) _pendingRollRequest = -1f;
                if (gp.dpad.right.wasPressedThisFrame) _pendingRollRequest = 1f;
                if (gp.startButton.wasPressedThisFrame) reset = true;
            }

            if (invertPressed)
            {
                invertPitch = !invertPitch;
                InvertPitchToggled?.Invoke();
            }
            if (rollModePressed) RollModeToggled?.Invoke();

            Throttle = Mathf.MoveTowards(Throttle, 1f, autoThrottleRate * dt);
            Afterburner = afterburner;
            AirbrakeHeld = airbrake;
            FireHeld = fire;
            AimHeld = aim;
            Roll = Mathf.Clamp(roll, -1f, 1f);
            Pitch = Mathf.Clamp(pitch, -1f, 1f) * (invertPitch ? -1f : 1f);
            Yaw = Mathf.Clamp(yaw, -1f, 1f);

            if (reset) ResetRequested?.Invoke();
        }

        /// <summary>
        /// Turns an on/off key into a deflection: starts partial, builds to full while held and
        /// returns to zero almost at once on release.
        /// </summary>
        private float ShapeKey(float current, float target, float dt)
        {
            if (target == 0f) return Mathf.MoveTowards(current, 0f, 14f * dt);
            if (current * target < keyStartDeflection) current = target * keyStartDeflection;
            return Mathf.MoveTowards(current, target, (1f - keyStartDeflection) / Mathf.Max(0.02f, keyRampTime) * dt);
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
