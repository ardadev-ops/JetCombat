using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Moves ailerons, tailplanes and rudders with what the pilot does. Purely visual.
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
        [Tooltip("How quickly the surfaces reach their position (per second).")]
        [SerializeField, Min(1f)] private float response = 16f;

        private Quaternion[][] _rest;
        private float _pitch, _roll, _yaw;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            _rest = new[] { RestOf(ailerons), RestOf(tailplanes), RestOf(rudders) };
        }

        private static Quaternion[] RestOf(Transform[] pair)
        {
            if (pair == null) return new Quaternion[0];
            Quaternion[] rest = new Quaternion[pair.Length];
            for (int i = 0; i < pair.Length; i++) rest[i] = pair[i] != null ? pair[i].localRotation : Quaternion.identity;
            return rest;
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

            Turn(ailerons, _rest[0], -_roll * aileronAngle, _roll * aileronAngle);
            Turn(tailplanes, _rest[1], _pitch * tailplaneAngle - _roll * tailplaneRollAngle, _pitch * tailplaneAngle + _roll * tailplaneRollAngle);
            Turn(rudders, _rest[2], _yaw * rudderAngle, _yaw * rudderAngle);
        }

        private static void Turn(Transform[] pair, Quaternion[] rest, float left, float right)
        {
            for (int i = 0; i < rest.Length; i++)
            {
                if (pair[i] != null) pair[i].localRotation = rest[i] * Quaternion.Euler(i == 0 ? left : right, 0f, 0f);
            }
        }
    }
}
