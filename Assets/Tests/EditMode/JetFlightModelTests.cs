using JetWars.Flight;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    /// <summary>Checks the promises of the flight model, not its exact tuning.</summary>
    public sealed class JetFlightModelTests
    {
        private const float Step = 0.02f;

        private GameObject _jet;
        private JetFlightModel _flight;

        [SetUp]
        public void CreateJet()
        {
            _jet = new GameObject("TestJet");
            _flight = _jet.AddComponent<JetFlightModel>(); // brings Rigidbody and input reader along
            _flight.Teleport(new Vector3(0f, 1000f, 0f), Quaternion.identity, 250f);
        }

        [TearDown]
        public void DestroyJet()
        {
            Object.DestroyImmediate(_jet);
        }

        [Test]
        public void WithoutInput_FliesStraightAndLevel()
        {
            Fly(new FlightCommand { Throttle = 1f }, 10f);
            Assert.AreEqual(0f, _flight.BankAngle, 0.01f);
            Assert.AreEqual(0f, _flight.PitchAngle, 0.01f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _flight.Heading), 0.01f);
        }

        [Test]
        public void FullThrottle_SettlesAtTopSpeed_AndAfterburnerIsFaster()
        {
            Fly(new FlightCommand { Throttle = 1f }, 60f);
            float cruise = _flight.ForwardSpeed;
            Assert.AreEqual(340f, cruise, 5f);
            Fly(new FlightCommand { Throttle = 1f, Afterburner = true }, 20f);
            Assert.Greater(_flight.ForwardSpeed, cruise + 50f);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void Banking_TurnsToThatSide_AndLevelsOutAfterRelease(float side)
        {
            Fly(new FlightCommand { Throttle = 1f, Roll = side }, 1f);
            Assert.Greater(_flight.BankAngle * side, 45f);
            Assert.Greater(Mathf.DeltaAngle(0f, _flight.Heading) * side, 20f);
            Fly(new FlightCommand { Throttle = 1f }, 2f);
            Assert.AreEqual(0f, _flight.BankAngle, 1f);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void RollManeuver_EndsLevelOnTheSameCourse(float side)
        {
            Fly(new FlightCommand { Throttle = 1f, RollManeuver = side }, Step);
            Assert.IsTrue(_flight.IsBarrelRolling);
            Fly(new FlightCommand { Throttle = 1f }, 3f);
            Assert.IsFalse(_flight.IsBarrelRolling);
            Assert.AreEqual(0f, _flight.BankAngle, 1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _flight.Heading), 2f);
        }

        [Test]
        public void SteeringAgainstARoll_InterruptsIt()
        {
            Fly(new FlightCommand { Throttle = 1f, RollManeuver = 1f }, Step);
            Fly(new FlightCommand { Throttle = 1f }, 0.2f);
            Fly(new FlightCommand { Throttle = 1f, Roll = -1f }, Step);
            Assert.IsFalse(_flight.IsBarrelRolling);
        }

        [Test]
        public void Airbrake_SlowsDownButNeverStalls()
        {
            Fly(new FlightCommand { Throttle = 1f, Airbrake = true, Afterburner = true }, 60f);
            Assert.Less(_flight.ForwardSpeed, 250f);
            Assert.IsFalse(_flight.IsStalling);
            Assert.IsFalse(_flight.AfterburnerActive);
        }

        [Test]
        public void HardTurn_CostsSpeedAndPullsG()
        {
            Fly(new FlightCommand { Throttle = 1f }, 60f);
            float before = _flight.ForwardSpeed;
            Fly(new FlightCommand { Throttle = 1f, Roll = 1f }, 4f);
            Assert.Greater(_flight.GLoad, 3f);
            Assert.Less(_flight.ForwardSpeed, before);
        }

        private void Fly(FlightCommand command, float seconds)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(seconds / Step));
            for (int i = 0; i < steps; i++)
            {
                _flight.Simulate(command, Step);
                command.RollManeuver = 0f;
            }
        }
    }
}
