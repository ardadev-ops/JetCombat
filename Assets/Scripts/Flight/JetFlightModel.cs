using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Arcade flight model for a jet, tuned for WASD-only flying.
    /// - W/S pitches the nose, A/D banks the jet: it holds the bank and turns by itself,
    ///   releasing A/D rolls back to level flight.
    /// - Climb bleeds speed, dives gain speed.
    /// - The flight path follows the nose with a speed-dependent lag, which gives the jet its mass.
    /// - How hard it turns at which speed, and what that costs, comes from <see cref="FlightEnvelope"/>.
    /// - Too slow: shaking and a warning first, then the nose drops until the jet is fast enough again.
    /// - A roll maneuver (Q/E or D-pad) rolls a full 360 degrees and
    ///   finishes wings level. Holding W/S through it carves a barrel roll / corkscrew.
    ///   Any new roll request or opposite bank input mid-roll interrupts the maneuver and
    ///   hands manual control back at the current bank angle (skill-based abort).
    /// - Hard turns build G-load (shown in the HUD) and bleed speed; afterburner makes
    ///   up for it. Pure rolls stay at 1 G and do not bleed energy.
    /// - Airbrake (X / gamepad B) trades speed for tighter turning; holding high G
    ///   builds a G-blackout tunnel vision that eases off once the pull is released.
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

        [Header("Turning and physics")]
        [SerializeField] private FlightEnvelope envelope = new FlightEnvelope();

        [Header("Speed (m/s)")]
        [Tooltip("Level top speed at full throttle without afterburner.")]
        [SerializeField] private float topSpeed = 340f;
        [Tooltip("Thrust acceleration at zero throttle.")]
        [SerializeField] private float minThrustAcceleration = 2.5f;
        [Tooltip("Thrust acceleration at full throttle.")]
        [SerializeField] private float maxThrustAcceleration = 60f;
        [SerializeField] private float afterburnerAcceleration = 50f;
        [Tooltip("0 = gravity does not change speed, 1 = full energy exchange (climb costs speed, dive gains speed).")]
        [SerializeField, Range(0f, 1f)] private float gravityInfluence = 0.7f;
        [Tooltip("Below this forward speed the jet loses authority and starts to sink.")]
        [SerializeField] private float stallSpeed = 80f;
        [SerializeField] private float stallSinkFactor = 1f;

        [Header("Handling")]
        [Tooltip("Pitch rate at full deflection and full speed (deg/s).")]
        [SerializeField] private float pitchRate = 95f;
        [Tooltip("Direct yaw rate from the gamepad's right stick (deg/s at full speed).")]
        [SerializeField] private float yawRate = 25f;
        [Tooltip("Bank angle commanded by holding A or D in assisted mode (degrees).")]
        [SerializeField, Range(10f, 80f)] private float maxBankAngle = 68f;
        [Tooltip("Maximum roll rate (deg/s). In assisted mode this is the bank-to-commanded-angle rate; in manual mode it is the direct roll rate from A/D.")]
        [SerializeField] private float maxRollRate = 210f;
        [Tooltip("How aggressively the jet rolls toward the commanded bank angle (assisted mode only).")]
        [SerializeField] private float bankRollGain = 8f;
        [Tooltip("Manual roll control: A/D rolls directly with no auto-level and no bank target. More skillful; release A/D to hold the current bank angle.")]
        [SerializeField] private bool manualRollControl;
        [Tooltip("Fraction of control authority that remains at zero speed.")]
        [SerializeField, Range(0f, 1f)] private float lowSpeedAuthority = 0.2f;
        [Tooltip("Speed at which full control authority is reached.")]
        [SerializeField] private float fullAuthoritySpeed = 130f;
        [Tooltip("How quickly the commanded rotation rates are reached (higher = snappier).")]
        [SerializeField] private float rotationResponse = 15f;

        [Header("Assists")]
        [Tooltip("Turn rate at 60 degrees of bank (deg/s), so banking with A/D turns the jet.")]
        [SerializeField] private float bankToTurnRate = 72f;
        [Tooltip("How quickly the velocity vector swings behind the nose (per second). Used while turnRealism is near 0; otherwise Path Response counts.")]
        [SerializeField] private float velocityAlignRate = 10f;
        [Tooltip("Direct yaw from A/D (deg/s). Moves the nose at once, before the bank has built up.")]
        [SerializeField] private float directTurnRate = 16f;

        [Header("Aiming")]
        [Tooltip("Pitch authority while the aim button is held, for fine corrections.")]
        [SerializeField, Range(0.2f, 1f)] private float aimPitchScale = 0.6f;
        [Tooltip("Bank angle while the aim button is held, as a share of the normal bank.")]
        [SerializeField, Range(0.2f, 1f)] private float aimBankScale = 0.65f;
        [Tooltip("Fastest pull of the nose towards the tracked drone while firing or aiming (deg/s, 0 = off).")]
        [SerializeField, Min(0f)] private float steerAssistRate = 24f;
        [Tooltip("Pull per degree of error. Higher = sticks harder to the target.")]
        [SerializeField, Min(0f)] private float steerAssistGain = 3.5f;

        [Header("Barrel Roll")]
        [Tooltip("Enable full 360-degree roll maneuvers.")]
        [SerializeField] private bool enableRollManeuver = true;
        [Tooltip("Roll rate during the maneuver in deg/s at full control authority.")]
        [SerializeField] private float rollManeuverRate = 430f;
        [Tooltip("Ease-out angle before the wings come level (degrees). Larger = softer stop.")]
        [SerializeField] private float rollManeuverEaseAngle = 60f;

        [Header("G-Force & Energy")]
        [Tooltip("Old G estimate at full turn rate and top speed. Used while turnRealism is near 0.")]
        [SerializeField] private float maxPullG = 8f;
        [Tooltip("Old speed loss in m/s² for every G above 1. Used while turnRealism is near 0; otherwise Turn Drag counts.")]
        [SerializeField] private float energyBleedPerG = 1.4f;

        [Header("Airbrake")]
        [Tooltip("Extra deceleration while the airbrake is held at high speed (m/s²). Fades out toward stall speed so holding the brake alone cannot stall the jet. Afterburner is disabled.")]
        [SerializeField] private float airbrakeDeceleration = 45f;
        [Tooltip("Pitch and bank-to-turn multiplier while braking (speed for turn rate).")]
        [SerializeField] private float airbrakeTurnBoost = 1.3f;
        [Tooltip("How much faster the velocity vector follows the nose while braking.")]
        [SerializeField] private float airbrakeAlignBoost = 1.4f;

        [Header("G-Blackout")]
        [Tooltip("G-load above which tunnel vision starts building.")]
        [SerializeField] private float blackoutStartG = 7.4f;
        [Tooltip("How fast blackout reaches 100% while pulling above the start G (per second).")]
        [SerializeField] private float blackoutBuildRate = 0.25f;
        [Tooltip("How fast blackout clears once the pull is eased (per second).")]
        [SerializeField] private float blackoutRecoveryRate = 0.8f;
        [Tooltip("Pitch authority lost at 100% blackout (0 = visual only).")]
        [SerializeField, Range(0f, 0.6f)] private float blackoutPitchPenalty = 0.1f;

        /// <summary>Forward speed in m/s along the flight path.&lt;/summary&gt;
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public bool IsStalling => ForwardSpeed > 1f && (ForwardSpeed < stallSpeed || _stalled);
        /// <summary>0 = plenty of speed, 1 = about to stall.</summary>
        public float StallWarning => envelope.StallWarning(ForwardSpeed, stallSpeed);
        /// <summary>Shaking of the airframe near its limit, 0..1.</summary>
        public float Buffet { get; private set; }
        public FlightEnvelope Envelope => envelope;
        public float Altitude => transform.position.y;
        public float Throttle => input != null ? input.Throttle : 0f;
        public bool AfterburnerActive { get; private set; }
        public float ForwardAcceleration { get; private set; }
        /// <summary>Bank angle in degrees, positive = right wing down.&lt;/summary&gt;
        public float BankAngle { get; private set; }
        /// <summary>Pitch angle in degrees, positive = nose up.&lt;/summary&gt;
        public float PitchAngle => Mathf.DeltaAngle(0f, _pitch);
        /// <summary>Compass course in degrees, 0..360.</summary>
        public float Heading => Mathf.Repeat(_heading, 360f);
        /// <summary>True while a full 360-degree roll maneuver is in progress.&lt;/summary&gt;
        public bool IsBarrelRolling => _rollManeuverDirection != 0f;
        /// <summary>True when A/D rolls directly without auto-level / bank assist.&lt;/summary&gt;
        public bool ManualRollControl => manualRollControl;
        /// <summary>
        /// G-load of the flown path. While the jet turns tighter than a real one could, the value is
        /// scaled down so that a full pull reads as the limit of the airframe (see ArcadeFactor).
        /// </summary>
        public float GLoad { get; private set; } = 1f;
        /// <summary>What the pilot asked for in the last step; drives the control surfaces.</summary>
        public FlightCommand Pilot { get; private set; }
        /// <summary>Current roll rate, -1..1 of the fastest normal roll.</summary>
        public float RollRate01 => Mathf.Clamp(_rollRateNow / Mathf.Max(1f, maxRollRate), -1f, 1f);
        /// <summary>Seconds of flight needed to pull the path out of a collision course, with time to react.</summary>
        public float PullUpTime
        {
            get
            {
                float rate = Mathf.Min(pitchRate, envelope.FullPullRate) * envelope.RateScale(ForwardSpeed, Authority(ForwardSpeed));
                return 0.8f + 1f / Mathf.Max(0.5f, PathResponse(ForwardSpeed)) + 1f / Mathf.Max(0.05f, rate * Mathf.Deg2Rad);
            }
        }
        /// <summary>True while the airbrake is held.&lt;/summary&gt;
        public bool AirbrakeActive { get; private set; }
        /// <summary>G-blackout level 0..1: builds above Blackout Start G, clears when easing off.&lt;/summary&gt;
        public float GBlackout { get; private set; }

        /// <summary>Seconds by which the steering assist trails a moving target.</summary>
        public float SteerAssistLag => steerAssistGain > 0.5f ? 1f / steerAssistGain : 0f;

        // Sine of the nose attitude a stalled jet sinks to (about 20 degrees down).
        private const float StallNoseDown = -0.34f;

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

        // Roll maneuver state: -1 left / +1 right / 0 idle. Remaining is the signed roll
        // angle left until the wings are level again (target is always a multiple of 360).
        private float _rollManeuverDirection;
        private float _rollManeuverRemaining;

        private bool _stalled;

        private float _assistHeading;
        private float _assistPitch;
        private float _assistUntil = -1f;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            if (input != null) input.RollModeToggled += ToggleManualRollControl;
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            _dragCoefficient = maxThrustAcceleration / Mathf.Pow(Mathf.Max(1f, topSpeed), 2f);

            // Start from whatever pose the object has in the scene.
            Vector3 fwd = transform.forward;
            _heading = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            _pitch = 0f;
            _roll = 0f;
        }

        private void OnDestroy()
        {
            if (input != null) input.RollModeToggled -= ToggleManualRollControl;
        }

        /// <summary>
        /// Switches between assisted bank-angle control and direct manual roll control.
        /// Any running roll maneuver is cancelled so the new mode takes over right away.
        /// </summary>
        public void ToggleManualRollControl()
        {
            manualRollControl = !manualRollControl;
            CancelRollManeuver();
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
            Simulate(new FlightCommand
            {
                Pitch = input.Pitch,
                Roll = input.Roll,
                Yaw = input.Yaw,
                Throttle = input.Throttle,
                Afterburner = input.Afterburner,
                Airbrake = input.AirbrakeHeld,
                Aim = input.AimHeld,
                RollManeuver = input.ConsumeRollRequest(),
            }, Time.fixedDeltaTime);
        }

        private float Authority(float speed)
        {
            return Mathf.Lerp(lowSpeedAuthority, 1f, Mathf.Clamp01(speed / Mathf.Max(1f, fullAuthoritySpeed)));
        }

        private float PathResponse(float speed)
        {
            return envelope.PathResponse(speed, velocityAlignRate * Authority(speed));
        }

        /// <summary>Advances the jet by one physics step. Knows nothing about keys or devices.</summary>
        public void Simulate(in FlightCommand command, float dt)
        {
            Pilot = command;
            float rollRequest = command.RollManeuver;
            if (rollRequest != 0f) StartRollManeuver(rollRequest);
            if (!enableRollManeuver && _rollManeuverDirection != 0f) EndRollManeuver();

            // Steering against the roll (A/D or stick) interrupts the maneuver: the auto-roll
            // stops right away and manual bank control takes over from the current angle.
            if (_rollManeuverDirection != 0f && command.Roll * _rollManeuverDirection < -0.2f)
            {
                CancelRollManeuver();
            }

            // --- Rotation rates -------------------------------------------------
            AirbrakeActive = command.Airbrake;
            float authority = Authority(ForwardSpeed);
            // Rolling only needs air over the ailerons; turning also needs lift, which the envelope limits.
            float turnScale = envelope.RateScale(ForwardSpeed, authority);
            float turnBoost = AirbrakeActive ? envelope.BrakeBoost(airbrakeTurnBoost) : 1f;
            float blackoutAuthority = 1f - GBlackout * blackoutPitchPenalty;

            float aimPitch = command.Aim ? aimPitchScale : 1f;
            float bankCommand = maxBankAngle * (command.Aim ? aimBankScale : 1f);
            float pitchTarget = command.Pitch * aimPitch * pitchRate * turnBoost * blackoutAuthority * turnScale;
            // A stalled wing cannot lift the nose any further.
            if (_stalled && pitchTarget > 0f) pitchTarget *= 0.2f;

            float rollTarget;
            if (_rollManeuverDirection != 0f)
            {
                // Full roll: hold the maneuver rate and ease out over the last few degrees
                // so the wings settle exactly level.
                float remaining = Mathf.Max(0f, _rollManeuverRemaining * _rollManeuverDirection);
                float ease = rollManeuverEaseAngle > 0.01f
                    ? Mathf.Clamp01(remaining / rollManeuverEaseAngle)
                    : 1f;
                rollTarget = _rollManeuverDirection * rollManeuverRate * ease * authority;
            }
            else if (manualRollControl)
            {
                // Direct roll: A/D is roll rate, release holds the current bank angle.
                rollTarget = command.Roll * maxRollRate * authority;
            }
            else
            {
                // A/D commands a bank angle (A = left, D = right); no input commands wings level.
                rollTarget = Mathf.Clamp((command.Roll * bankCommand - _roll) * bankRollGain, -maxRollRate, maxRollRate) * authority;
            }

            // Banking turns the jet. Fades out when the nose points steeply up or down,
            // so loops and vertical climbs stay straight. A full roll is a pure roll, so
            // bank-to-turn is off until the wings are level again.
            float turnFactor = Mathf.Clamp01((Mathf.Cos(_pitch * Mathf.Deg2Rad) - 0.2f) / 0.6f);
            float bankToTurn = _rollManeuverDirection != 0f
                ? 0f
                : Mathf.Sin(_roll * Mathf.Deg2Rad) * bankToTurnRate * turnBoost * turnFactor;
            float directTurn = _rollManeuverDirection != 0f ? 0f : command.Roll * directTurnRate * turnFactor;
            float yawTarget = (command.Yaw * yawRate + bankToTurn + directTurn) * turnScale;
            envelope.LimitPull(ref pitchTarget, ref yawTarget, turnScale * turnBoost);

            float response = 1f - Mathf.Exp(-rotationResponse * dt);
            _pitchRateNow = Mathf.Lerp(_pitchRateNow, pitchTarget, response);
            _rollRateNow = Mathf.Lerp(_rollRateNow, rollTarget, response);
            _yawRateNow = Mathf.Lerp(_yawRateNow, yawTarget, response);

            _pitch += _pitchRateNow * dt;
            _roll += _rollRateNow * dt;
            _heading += _yawRateNow * dt;
            ApplySteerAssist(command, turnScale, dt);
            ApplyStall(dt);

            if (_rollManeuverDirection != 0f)
            {
                _rollManeuverRemaining -= _rollRateNow * dt;
                if (_rollManeuverRemaining * _rollManeuverDirection <= 1.5f)
                {
                    // Land exactly on the wings-level target and roll rate zeroed cleanly.
                    // roll + remaining is the target, so adding the remainder lands on it.
                    _roll += _rollManeuverRemaining;
                    _rollRateNow = 0f;
                    EndRollManeuver();
                }
            }
            else
            {
                // Keep bank in [-180, 180] so manual rolls never accumulate unbounded
                // angles (assisted auto-level and new roll maneuvers stay shortest-path).
                _roll = Mathf.DeltaAngle(0f, _roll);
            }

            // --- G-load ----------------------------------------------------------
            // The old estimate from turn rate and speed. It only still counts while turnRealism is near 0.
            float turnRate = Mathf.Sqrt(_pitchRateNow * _pitchRateNow + _yawRateNow * _yawRateNow);
            float rateFactor = Mathf.Clamp01(turnRate / Mathf.Max(1f, pitchRate));
            float speedFactor = Mathf.Clamp01(ForwardSpeed / Mathf.Max(1f, topSpeed));
            float estimatedLoad = 1f + maxPullG * rateFactor * speedFactor;
            float load = Mathf.Lerp(estimatedLoad, Mathf.Abs(GLoad), envelope.Physics);

            // Sustained high G builds tunnel vision; easing off clears it faster.
            float gRange = Mathf.Max(0.5f, 1f + maxPullG - blackoutStartG);
            float gExcess = Mathf.Clamp01((load - blackoutStartG) / gRange);
            GBlackout = gExcess > 0f
                ? Mathf.Clamp01(GBlackout + gExcess * blackoutBuildRate * dt)
                : Mathf.Max(0f, GBlackout - blackoutRecoveryRate * dt);

            // Heading around world up, then pitch around the right axis, then bank around forward.
            Quaternion level = Quaternion.Euler(0f, _heading, 0f) * Quaternion.Euler(-_pitch, 0f, 0f);
            Quaternion targetRotation = level * Quaternion.Euler(0f, 0f, -_roll);
            Vector3 forward = targetRotation * Vector3.forward;

            // --- Thrust, drag and gravity along the nose -------------------------
            float throttle = command.Throttle;
            AfterburnerActive = command.Afterburner && !AirbrakeActive;

            float thrustAccel = Mathf.Lerp(minThrustAcceleration, maxThrustAcceleration, throttle);
            if (AfterburnerActive) thrustAccel += afterburnerAcceleration;

            float dragAccel = ForwardSpeed * ForwardSpeed * _dragCoefficient;
            float gravityAlongNose = -9.81f * forward.y * gravityInfluence;
            // Induced drag: sustained hard turns bleed speed unless the afterburner helps.
            float inducedDrag = Mathf.Lerp(Mathf.Max(0f, load - 1f) * energyBleedPerG, envelope.TurnDrag(load, ForwardSpeed), envelope.Physics);
            if (AirbrakeActive) inducedDrag += envelope.BrakeTurnDrag(turnRate / Mathf.Max(1f, envelope.FullPullRate * turnScale), ForwardSpeed);
            // Airbrake bites hardest at high speed and fades near stall speed, so holding
            // it through a dogfight turn tightens the jet without stalling it outright.
            float brakeEffectiveness = Mathf.Clamp01((ForwardSpeed - stallSpeed) / 120f);
            float brakeDrag = AirbrakeActive ? airbrakeDeceleration * brakeEffectiveness : 0f;
            ForwardAcceleration = thrustAccel - dragAccel + gravityAlongNose - inducedDrag - brakeDrag;
            float speed = Mathf.Max(0f, ForwardSpeed + ForwardAcceleration * dt);

            // --- Velocity follows the nose ---------------------------------------
            // Only the direction is steered; the speed magnitude is kept, so turning
            // and looping does not bleed energy (climbing and diving still do).
            Vector3 velocity = _rb.linearVelocity;
            Vector3 direction = velocity.sqrMagnitude > 0.01f ? velocity.normalized : forward;
            float alignRate = PathResponse(speed) * (AirbrakeActive ? airbrakeAlignBoost : 1f);
            float align = 1f - Mathf.Exp(-alignRate * dt);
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

            bool inverted = _rollManeuverDirection == 0f && Mathf.Cos(_roll * Mathf.Deg2Rad) < 0f;
            GLoad = PathLoad.Measure(velocity, newVelocity, dt, level, inverted, envelope.ArcadeFactor(speed, Authority(speed)));
            Buffet = envelope.Buffet(Mathf.Abs(GLoad), speed, stallSpeed);
            ForwardSpeed = speed;
            BankAngle = Mathf.DeltaAngle(0f, _roll);
        }

        /// <summary>
        /// Asks the jet to ease its nose towards a heading and pitch (degrees, nose up positive).
        /// The gun calls this every frame while a drone is tracked; it lapses on its own.
        /// </summary>
        public void RequestSteerAssist(float heading, float pitch)
        {
            _assistHeading = heading;
            _assistPitch = pitch;
            _assistUntil = Time.time + 0.1f;
        }

        /// <summary>
        /// Stall without surprises: the nose sinks straight ahead until the dive has brought back
        /// enough speed. Heading and bank stay under control, so the jet can never spin.
        /// </summary>
        private void ApplyStall(float dt)
        {
            if (envelope.Physics <= 0f) _stalled = false;
            else if (ForwardSpeed < stallSpeed) _stalled = true;
            else if (ForwardSpeed > envelope.StallRecoverySpeed) _stalled = false;
            if (!_stalled) return;

            float pitch = _pitch * Mathf.Deg2Rad;
            if (Mathf.Sin(pitch) < StallNoseDown) return;
            // Over the top of a loop "down" is the other way round.
            _pitch -= (Mathf.Cos(pitch) >= 0f ? 1f : -1f) * envelope.StallNoseRate * dt;
        }

        private void ApplySteerAssist(in FlightCommand command, float turnScale, float dt)
        {
            if (Time.time > _assistUntil || _rollManeuverDirection != 0f) return;
            // Heading flips when the nose is near vertical or the jet is inverted in a loop.
            if (Mathf.Cos(_pitch * Mathf.Deg2Rad) < 0.35f) return;

            // The assist may not turn tighter than the jet itself.
            float limit = Mathf.Lerp(steerAssistRate, Mathf.Min(steerAssistRate, envelope.FullPullRate * turnScale), envelope.Physics);
            _heading += AssistStep(Mathf.DeltaAngle(_heading, _assistHeading), command.Roll, limit) * dt;
            _pitch += AssistStep(Mathf.DeltaAngle(_pitch, _assistPitch), command.Pitch, limit) * dt;
        }

        /// <summary>Steering away from the target nearly switches the pull off: the player always wins.</summary>
        private float AssistStep(float error, float playerInput, float limit)
        {
            float rate = Mathf.Clamp(error * steerAssistGain, -limit, limit);
            return playerInput * error < -0.05f ? rate * 0.1f : rate;
        }

        /// <summary>
        /// Starts a full 360-degree roll in the given direction (-1 left, +1 right) that
        /// finishes wings level. If a roll is already running, any request interrupts it
        /// and returns to manual control instead, so a second press cancels a roll.
        /// </summary>
        public void StartRollManeuver(float direction)
        {
            if (!enableRollManeuver || Mathf.Approximately(direction, 0f)) return;

            if (_rollManeuverDirection != 0f)
            {
                CancelRollManeuver();
                return;
            }

            // Full turn from the current bank angle to the next wings-level orientation.
            float sign = direction > 0f ? 1f : -1f;
            _rollManeuverDirection = sign;
            _rollManeuverRemaining = sign * 360f - _roll;
        }

        /// <summary>
        /// Aborts a running roll maneuver and hands manual bank control back at the current
        /// bank angle. The roll rate is capped to the manual roll rate so the jet answers
        /// the player's input immediately instead of coasting on at maneuver speed.
        /// </summary>
        public void CancelRollManeuver()
        {
            if (_rollManeuverDirection == 0f) return;

            _rollManeuverDirection = 0f;
            _rollManeuverRemaining = 0f;
            _roll = Mathf.DeltaAngle(0f, _roll);
            _rollRateNow = Mathf.Clamp(_rollRateNow, -maxRollRate, maxRollRate);
        }

        private void EndRollManeuver()
        {
            _rollManeuverDirection = 0f;
            _rollManeuverRemaining = 0f;
            _roll = Mathf.DeltaAngle(0f, _roll);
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
            _rollManeuverDirection = 0f;
            _rollManeuverRemaining = 0f;
            _assistUntil = -1f;
            _stalled = false;
            Buffet = 0f;
            if (input != null) input.ConsumeRollRequest();

            Quaternion levelRotation = Quaternion.Euler(0f, _heading, 0f);
            transform.SetPositionAndRotation(position, levelRotation);
            _rb.position = position;
            _rb.rotation = levelRotation;
            _rb.linearVelocity = levelRotation * Vector3.forward * startSpeed;
            _rb.angularVelocity = Vector3.zero;

            ForwardSpeed = startSpeed;
            ForwardAcceleration = 0f;
            BankAngle = 0f;
            GLoad = 1f;
            GBlackout = 0f;
            AfterburnerActive = false;
            AirbrakeActive = false;
            Physics.SyncTransforms();
        }

        private void OnValidate()
        {
            envelope.Refresh();
            topSpeed = Mathf.Max(10f, topSpeed);
            maxThrustAcceleration = Mathf.Max(1f, maxThrustAcceleration);
            pitchRate = Mathf.Max(1f, pitchRate);
            yawRate = Mathf.Max(1f, yawRate);
            maxRollRate = Mathf.Max(1f, maxRollRate);
            fullAuthoritySpeed = Mathf.Max(1f, fullAuthoritySpeed);
            stallSpeed = Mathf.Max(1f, stallSpeed);
            rollManeuverRate = Mathf.Max(30f, rollManeuverRate);
            rollManeuverEaseAngle = Mathf.Max(0f, rollManeuverEaseAngle);
            maxPullG = Mathf.Max(0f, maxPullG);
            energyBleedPerG = Mathf.Max(0f, energyBleedPerG);
            airbrakeDeceleration = Mathf.Max(0f, airbrakeDeceleration);
            airbrakeTurnBoost = Mathf.Max(1f, airbrakeTurnBoost);
            airbrakeAlignBoost = Mathf.Max(1f, airbrakeAlignBoost);
            blackoutStartG = Mathf.Max(1f, blackoutStartG);
            blackoutBuildRate = Mathf.Max(0f, blackoutBuildRate);
            blackoutRecoveryRate = Mathf.Max(0f, blackoutRecoveryRate);
            if (input == null) input = GetComponent<JetInputReader>();
        }
    }
}
