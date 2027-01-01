using System.Collections.Generic;
using JetWars.Ports.Ozz;
using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Moves ailerons, tailplanes and rudders with what the pilot does. Purely visual.
    /// Every movement is a pose of its own; they are added up as layers, so a pull, a roll and the
    /// airbrake can share a surface.
    /// Every surface hangs under a pivot whose local X axis is the hinge; positive turns the trailing edge up.
    /// </summary>
    public sealed class JetControlSurfaces : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [Tooltip("Left, right.")]
        [SerializeField] private Transform[] ailerons;
        [SerializeField] private Transform[] tailplanes;
        [SerializeField] private Transform[] rudders;
        [Header("Deflection (degrees)")]
        [SerializeField, Range(0f, 45f)] private float aileronAngle = 24f;
        [SerializeField, Range(0f, 45f)] private float tailplaneAngle = 17f;
        [Tooltip("Extra opposite movement of the tailplanes while rolling.")]
        [SerializeField, Range(0f, 20f)] private float tailplaneRollAngle = 7f;
        [SerializeField, Range(0f, 45f)] private float rudderAngle = 18f;
        [Tooltip("Airbrake: both ailerons up, rudders spread apart.")]
        [SerializeField, Range(0f, 50f)] private float brakeAngle = 32f;
        [Tooltip("Trembling of the surfaces in hard turns.")]
        [SerializeField, Range(0f, 8f)] private float flutterAngle = 2.5f;
        [Tooltip("How quickly the surfaces reach their position (per second).")]
        [SerializeField, Min(1f)] private float response = 16f;

        private const int Joints = 6;
        // Two uneven swings per round, so it does not look like a motor.
        private static readonly FloatTrack Flutter = new FloatTrack(new[] { 0f, 0.14f, 0.31f, 0.47f, 0.66f, 0.83f, 1f }, new[] { 0f, 1f, -0.7f, 0.25f, -1f, 0.6f, 0f });

        private readonly Transform[] _surfaces = new Transform[Joints];
        private readonly JointPose[] _rest = new JointPose[Joints], _pose = new JointPose[Joints];
        private readonly List<BlendLayer> _base = new List<BlendLayer>(), _layers = new List<BlendLayer>();
        private BlendLayer _pull, _turn, _steer, _brake, _shake;
        private float _pitch, _roll, _yaw, _braking;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            Take(ailerons, 0);
            Take(tailplanes, 2);
            Take(rudders, 4);
            // Left and right aileron, tailplane, rudder, in degrees; positive is trailing edge up or to the right.
            _pull = Layer(0f, 0f, tailplaneAngle, tailplaneAngle, 0f, 0f);
            _turn = Layer(-aileronAngle, aileronAngle, -tailplaneRollAngle, tailplaneRollAngle, 0f, 0f);
            _steer = Layer(0f, 0f, 0f, 0f, rudderAngle, rudderAngle);
            _brake = Layer(brakeAngle, brakeAngle, 0f, 0f, -brakeAngle * 0.8f, brakeAngle * 0.8f);
            _shake = Layer(flutterAngle, -flutterAngle * 0.8f, flutterAngle * 0.6f, flutterAngle * 0.5f, flutterAngle * 0.7f, -flutterAngle * 0.7f);
        }

        private void Take(Transform[] pair, int first)
        {
            for (int i = 0; i < 2; i++)
            {
                Transform surface = pair != null && i < pair.Length ? pair[i] : null;
                _surfaces[first + i] = surface;
                _rest[first + i] = JointPose.Identity;
                if (surface != null) _rest[first + i].Rotation = surface.localRotation;
            }
        }

        private BlendLayer Layer(params float[] degrees)
        {
            BlendLayer layer = new BlendLayer(Joints);
            for (int i = 0; i < Joints; i++) layer.Pose[i].Rotation = Quaternion.Euler(degrees[i], 0f, 0f);
            _layers.Add(layer);
            return layer;
        }

        private void LateUpdate()
        {
            if (flight == null) return;
            FlightCommand pilot = flight.Pilot;
            float blend = 1f - Mathf.Exp(-response * Time.deltaTime);
            // A held turn needs a steady pull on the stick, a roll needs the ailerons only while it turns.
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(pilot.Pitch + 0.35f * Mathf.Abs(pilot.Roll), -1f, 1f), blend);
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(flight.RollRate01 + 0.25f * pilot.Roll, -1f, 1f), blend);
            _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(pilot.Yaw + 0.4f * pilot.Roll, -1f, 1f), blend);

            _braking = Mathf.Lerp(_braking, flight.AirbrakeActive ? 1f : 0f, blend * 0.5f);

            _pull.Weight = _pitch;
            _turn.Weight = _roll;
            _steer.Weight = _yaw;
            _brake.Weight = _braking;
            _shake.Weight = Flutter.Sample(Mathf.Repeat(Time.time * 6.5f, 1f)) * Mathf.Clamp01(flight.Buffet);
            BlendingJob.Run(_rest, _base, _layers, _pose);
            for (int i = 0; i < Joints; i++)
            {
                if (_surfaces[i] != null) _surfaces[i].localRotation = _pose[i].Rotation;
            }
        }
    }
}
