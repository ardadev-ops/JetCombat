using JetWars.Flight;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    /// <summary>Speed decides how well the jet turns, and turning decides how fast it stays.</summary>
    public sealed class FlightPhysicsTests
    {
        private const float Step = 0.02f;

        private GameObject _jet;
        private JetFlightModel _flight;
        private Rigidbody _body;
        private Vector3 _position;

        [SetUp]
        public void CreateJet()
        {
            _jet = new GameObject("TestJet");
            _flight = _jet.AddComponent<JetFlightModel>();
            _body = _jet.GetComponent<Rigidbody>();
            Launch(250f);
        }

        [TearDown]
        public void DestroyJet()
        {
            Object.DestroyImmediate(_jet);
        }

        [Test]
        public void ThereIsABestTurningSpeed()
        {
            FlightEnvelope envelope = _flight.Envelope;
            float corner = envelope.CornerSpeed;
            Assert.AreEqual(240f, corner, 10f);
            float best = envelope.RateScale(corner, 1f);
            Assert.Greater(best, envelope.RateScale(150f, 1f) * 1.1f);
            Assert.Greater(best, envelope.RateScale(400f, 1f) * 1.1f);
        }

        [Test]
        public void FasterThanCornerSpeed_FliesWiderTurns()
        {
            Assert.Greater(FlownRadius(420f), FlownRadius(330f) * 1.15f);
            Assert.Greater(FlownRadius(330f), FlownRadius(240f) * 1.15f);
        }

        [Test]
        public void FullRealism_MatchesTheTextbook()
        {
            // 9 g at 340 m/s: 14.8 deg/s and 1.3 km radius.
            _flight.Envelope.TurnRealism = 1f;
            float rate = _flight.Envelope.RateScale(340f, 1f) * _flight.Envelope.FullPullRate;
            Assert.AreEqual(14.8f, rate, 0.1f);
            Assert.AreEqual(1317f, FlightEnvelope.TurnRadius(340f, rate), 10f);

            // And the flown path really shows these 9 g, without any display scaling.
            Launch(340f);
            Fly(new FlightCommand { Throttle = 1f, Roll = 1f, Pitch = 0.9f }, 1.5f);
            Assert.AreEqual(9f, _flight.GLoad, 1f);
            Assert.AreEqual(1f, _flight.Envelope.ArcadeFactor(340f, 1f), 0.001f);
        }

        [Test]
        public void StraightFlight_IsOneG_AndPushingGoesNegative()
        {
            Fly(new FlightCommand { Throttle = 1f }, 2f);
            Assert.AreEqual(1f, _flight.GLoad, 0.01f);
            Fly(new FlightCommand { Throttle = 1f, Pitch = -1f }, 0.5f);
            Assert.Less(_flight.GLoad, 0f);
        }

        [Test]
        public void HardTurnsCostSpeed_AndADiveBringsItBack()
        {
            Launch(300f);
            Fly(new FlightCommand { Throttle = 1f }, 3f);
            float straight = _flight.ForwardSpeed;
            Launch(300f);
            Fly(new FlightCommand { Throttle = 1f, Roll = 1f }, 3f);
            float turned = _flight.ForwardSpeed;
            Assert.Less(turned, straight - 15f);

            Fly(new FlightCommand { Throttle = 1f, Pitch = -1f }, 1.2f);
            Fly(new FlightCommand { Throttle = 1f }, 3f);
            Assert.Greater(_flight.ForwardSpeed, turned + 15f);
        }

        [Test]
        public void AfterburnerAllTheTime_IsNotTheBestTurn()
        {
            Launch(300f);
            FlightCommand turn = new FlightCommand { Throttle = 1f, Roll = 1f };
            Fly(turn, 8f);
            float radius = Radius(turn);
            Launch(300f);
            turn.Afterburner = true;
            Fly(turn, 8f);
            Assert.Greater(Radius(turn), radius * 1.3f);
        }

        [Test]
        public void TheNoseAnswersAtOnce_ThePathFollowsLater()
        {
            Launch(300f);
            Fly(new FlightCommand { Throttle = 1f, Pitch = 1f }, 0.3f);
            float path = Mathf.Atan2(_body.linearVelocity.y, _body.linearVelocity.z) * Mathf.Rad2Deg;
            Assert.Greater(_flight.PitchAngle, 7f);
            Assert.Less(path, _flight.PitchAngle * 0.7f);
            Fly(new FlightCommand { Throttle = 1f }, 1.5f);
            path = Mathf.Atan2(_body.linearVelocity.y, _body.linearVelocity.z) * Mathf.Rad2Deg;
            Assert.AreEqual(_flight.PitchAngle, path, 1f);
        }

        [Test]
        public void Stall_WarnsFirst_DropsTheNose_AndRecoversByItself()
        {
            Launch(120f);
            FlightCommand idle = new FlightCommand { Pitch = 0.3f };
            float warnedAt = -1f, stalledAt = -1f;
            for (float time = 0f; time < 12f && stalledAt < 0f; time += Step)
            {
                Fly(idle, Step);
                if (warnedAt < 0f && _flight.StallWarning > 0.05f) warnedAt = time;
                if (_flight.IsStalling) stalledAt = time;
            }
            Assert.Greater(warnedAt, 0f);
            Assert.Greater(stalledAt, warnedAt + 0.5f);

            float heading = _flight.Heading, pitch = _flight.PitchAngle;
            Fly(idle, 1f);
            Assert.Less(_flight.PitchAngle, pitch - 10f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(heading, _flight.Heading), 0.1f); // no spin
            Assert.AreEqual(0f, _flight.BankAngle, 0.1f);

            Fly(new FlightCommand { Throttle = 1f }, 2f);
            Assert.IsFalse(_flight.IsStalling);
        }

        [Test]
        public void HoldingBrakeAndFullPull_EndsInAStall_TurningAloneOnlyWarns()
        {
            Launch(340f);
            FlightCommand turn = new FlightCommand { Throttle = 1f, Roll = 1f, Airbrake = true };
            Assert.Less(StallTime(turn, 15f), 0f); // the usual way to stay behind a drone is safe
            Assert.Greater(_flight.StallWarning, 0.1f);

            Launch(340f);
            turn.Pitch = 0.6f;
            turn.Roll = 0.9f;
            Assert.Greater(StallTime(turn, 15f), 3f);
        }

        [Test]
        public void OtherTimeSteps_FlyNearlyTheSamePath()
        {
            FlightCommand turn = new FlightCommand { Throttle = 1f, Roll = 1f, Pitch = 0.2f };
            Launch(300f);
            Fly(turn, 4f, 0.02f);
            Vector3 normal = _position;
            float speed = _flight.ForwardSpeed;
            Launch(300f);
            Fly(turn, 4f, 0.01f);
            Assert.Less((_position - normal).magnitude, 25f); // of about 1.1 km flown
            Assert.AreEqual(speed, _flight.ForwardSpeed, 2f);
        }

        /// <summary>Numbers recorded from the flight model before the new rules (commit 2119502).</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RealismZero_FliesLikeBefore(int index)
        {
            _flight.Envelope.TurnRealism = 0f;
            float[][] before =
            {
                // speed, seconds, pitch, roll, brake -> speed, heading, pitch, x, y, z
                new[] { 300f, 6f, 0f, 1f, 0f, 312.095f, 118.561f, 0f, 297.01f, 1000f, 287.98f },
                new[] { 340f, 5f, 1f, 0f, 0f, 314.050f, 0f, 91.946f, 0f, 1185.23f, 258.72f },
                new[] { 340f, 4f, 0.6f, -1f, 1f, 221.163f, 286.919f, -68.212f, 244.71f, 1204.76f, 122.65f },
                new[] { 250f, 5f, 0f, 0f, 0f, 322.781f, 0f, 0f, 0f, 1000f, 1477.28f },
            };
            float[] run = before[index];
            Launch(run[0]);
            Fly(new FlightCommand { Throttle = 1f, Pitch = run[2], Roll = run[3], Airbrake = run[4] > 0f }, run[1]);
            Assert.AreEqual(run[5], _flight.ForwardSpeed, 0.1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(run[6], _flight.Heading), 0.1f);
            Assert.AreEqual(run[7], _flight.PitchAngle, 0.1f);
            Assert.Less((_position - new Vector3(run[8], run[9], run[10])).magnitude, 1f);
        }

        /// <summary>A stand-in for a beginner: only steers towards the drone, brakes when close, knows no tactics.</summary>
        [TestCase(1f)]
        [TestCase(-1f)]
        public void ABeginnerCanFollowADrone(float side)
        {
            Launch(230f);
            float onTarget = 0f, longest = 0f;
            for (float time = 0f; time < 45f; time += Step)
            {
                // A patrolling drone: 95 m/s on a circle, starting off to the side.
                float angle = time * 95f / 260f;
                Vector3 drone = new Vector3(side * (700f + Mathf.Cos(angle) * 260f), 1060f, 1100f + Mathf.Sin(angle) * 260f);
                Vector3 to = drone - _position;
                float heading = Mathf.DeltaAngle(_flight.Heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                float climb = Mathf.Atan2(to.y, Mathf.Sqrt(to.x * to.x + to.z * to.z)) * Mathf.Rad2Deg - _flight.PitchAngle;
                Fly(new FlightCommand
                {
                    Throttle = 1f,
                    Roll = Mathf.Clamp(heading / 25f, -1f, 1f),
                    Pitch = Mathf.Clamp(climb / 15f, -1f, 1f),
                    Airbrake = to.magnitude < 900f && _flight.ForwardSpeed > 170f,
                }, Step);
                bool close = Mathf.Abs(heading) < 7f && Mathf.Abs(climb) < 7f;
                onTarget = close ? onTarget + Step : 0f;
                longest = Mathf.Max(longest, onTarget);
                Assert.IsFalse(_flight.IsStalling);
            }
            Assert.Greater(longest, 2f); // a missile lock needs 0.9 s
        }

        [Test]
        public void Cone_OnlyWhileAcceleratingThroughSoundSpeed()
        {
            Assert.AreEqual(0f, VapourRules.Cone(340f, 0f, 325f, 385f), 0.001f);
            Assert.Greater(VapourRules.Cone(355f, 40f, 325f, 385f), 0.9f);
            Assert.AreEqual(0f, VapourRules.Cone(430f, 40f, 325f, 385f), 0.001f);
            Assert.AreEqual(0f, VapourRules.Wing(1f, 4f, 7.5f), 0.001f);
        }

        /// <summary>Seconds until the first stall, or -1.</summary>
        private float StallTime(FlightCommand command, float seconds)
        {
            for (float time = 0f; time < seconds; time += Step)
            {
                Fly(command, Step);
                if (_flight.IsStalling) return time;
            }
            return -1f;
        }

        private float FlownRadius(float speed)
        {
            Launch(speed);
            FlightCommand turn = new FlightCommand { Throttle = 1f, Roll = 1f };
            Fly(turn, 0.8f);
            return Radius(turn);
        }

        private float Radius(FlightCommand command)
        {
            Vector3 before = _body.linearVelocity;
            Fly(command, 0.1f);
            float turned = Vector3.Angle(before, _body.linearVelocity) * Mathf.Deg2Rad;
            return _flight.ForwardSpeed * 0.1f / Mathf.Max(0.0001f, turned);
        }

        private void Launch(float speed)
        {
            _position = new Vector3(0f, 1000f, 0f);
            _flight.Teleport(_position, Quaternion.identity, speed);
        }

        private void Fly(FlightCommand command, float seconds, float step = Step)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(seconds / step));
            for (int i = 0; i < steps; i++)
            {
                _flight.Simulate(command, step);
                _position += _body.linearVelocity * step;
            }
        }
    }
}
