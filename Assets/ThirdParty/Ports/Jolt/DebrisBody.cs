// C# port of parts of Jolt Physics (MIT, Copyright 2021 Jorrit Rouwe, https://github.com/jrouwe/JoltPhysics, 294d99a):
// MotionProperties, BoxShape::GetSupportingFace, ContactConstraintManager, AxisConstraintPart, AngleConstraintPart,
// Body::UpdateSleepStateInternal. Narrowed to what rubble needs: one box against the ground plane below it.
using UnityEngine;

namespace JetWars.Ports.Jolt
{
    /// <summary>A rigid box that falls, bounces, tumbles, slides and comes to rest on a plane.</summary>
    public sealed class DebrisBody
    {
        // PhysicsSettings.h
        private const float Baumgarte = 0.2f, SpeculativeDistance = 0.02f, Slop = 0.02f, MaxPenetration = 0.2f;
        private const float MinVelocityForRestitution = 1f, TimeBeforeSleep = 0.5f, SleepVelocity = 0.03f;
        private const int VelocitySteps = 10, PositionSteps = 2, MaxContacts = 4;
        // BodyCreationSettings.h
        private const float LinearDamping = 0.05f, AngularDamping = 0.05f, MaxLinearVelocity = 500f, MaxAngularVelocity = 0.25f * Mathf.PI * 60f;

        public Vector3 Position, Velocity, Spin;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 HalfSize { get; private set; }
        public float Friction = 0.6f, Restitution = 0.2f;
        public bool Asleep { get; private set; }

        private float _invMass;
        private Vector3 _invInertia;
        private readonly Vector3[] _local = new Vector3[MaxContacts], _arm = new Vector3[MaxContacts];
        private readonly float[] _mass = new float[MaxContacts], _bias = new float[MaxContacts], _push = new float[MaxContacts], _reach = new float[MaxContacts];
        private readonly Vector3[] _sleepCentre = new Vector3[3];
        private readonly float[] _sleepRadius = new float[3];
        private float _sleepTime;

        /// <summary>Starts a new flight.</summary>
        public void Launch(Vector3 position, Quaternion rotation, Vector3 halfSize, Vector3 velocity, Vector3 spin, float density = 2400f)
        {
            Position = position;
            Rotation = rotation;
            HalfSize = halfSize;
            Velocity = velocity;
            Spin = spin;
            float mass = 8f * halfSize.x * halfSize.y * halfSize.z * density;
            _invMass = 1f / mass;
            Vector3 s = new Vector3(halfSize.x * halfSize.x, halfSize.y * halfSize.y, halfSize.z * halfSize.z) * 4f;
            _invInertia = new Vector3(12f / (mass * (s.y + s.z)), 12f / (mass * (s.x + s.z)), 12f / (mass * (s.x + s.y)));
            Asleep = false;
            ResetSleep();
        }

        /// <summary>The ground below has changed.</summary>
        public void Wake()
        {
            Asleep = false;
            ResetSleep();
        }

        /// <summary>
        /// One collision step as in PhysicsSystem::Update: forces, contacts, velocities, positions, position
        /// error, sleep. The ground is the plane through "on" with the normal "up".
        /// </summary>
        /// <returns>Speed of the impact along the normal, 0 without a new hit.</returns>
        public float Step(float dt, Vector3 gravity, Vector3 on, Vector3 up)
        {
            if (Asleep) return 0f;
            Velocity = (Velocity + gravity * dt) * Mathf.Max(0f, 1f - LinearDamping * dt);
            Spin *= Mathf.Max(0f, 1f - AngularDamping * dt);
            Velocity = Limit(Velocity, MaxLinearVelocity);
            Spin = Limit(Spin, MaxAngularVelocity);

            int contacts = FindContacts(on, up);
            float impact = contacts > 0 ? SolveVelocities(contacts, dt, gravity, on, up) : 0f;

            Position += Velocity * dt;
            Turn(Spin * dt);
            for (int i = 0; i < PositionSteps && contacts > 0; i++) if (!SolvePositions(contacts, on, up)) break;
            if (RestedLongEnough(dt))
            {
                Asleep = true;
                Velocity = Spin = Vector3.zero;
            }
            return impact;
        }

        /// <summary>Corners of the face that points most towards the ground, if they touch it.</summary>
        private int FindContacts(Vector3 on, Vector3 up)
        {
            Vector3 down = Quaternion.Inverse(Rotation) * -up, h = HalfSize;
            int axis = Mathf.Abs(down.x) > Mathf.Abs(down.y) ? (Mathf.Abs(down.x) > Mathf.Abs(down.z) ? 0 : 2) : (Mathf.Abs(down.y) > Mathf.Abs(down.z) ? 1 : 2);
            int u = (axis + 1) % 3, v = (axis + 2) % 3, count = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = Vector3.zero;
                corner[axis] = down[axis] < 0f ? -h[axis] : h[axis];
                corner[u] = (i & 1) == 0 ? -h[u] : h[u];
                corner[v] = (i & 2) == 0 ? -h[v] : h[v];
                if (Vector3.Dot(Position + Rotation * corner - on, up) < SpeculativeDistance) _local[count++] = corner;
            }
            return count;
        }

        private float SolveVelocities(int contacts, float dt, Vector3 gravity, Vector3 on, Vector3 up)
        {
            float impact = 0f;
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < contacts; i++)
            {
                _arm[i] = Rotation * _local[i];
                _push[i] = 0f;
                centre += _arm[i] / contacts;
                float gap = Vector3.Dot(Position + _arm[i] - on, up), speed = Vector3.Dot(PointVelocity(_arm[i]), up);
                // A gap may be closed within this step, but not more.
                float speculative = Mathf.Max(0f, gap / dt), bias = speculative;
                if (Restitution > 0f && speed < -MinVelocityForRestitution && speed < -speculative)
                {
                    // Gravity of this step must not add to the bounce.
                    bias = Restitution * (speed - Mathf.Min(0f, Vector3.Dot(gravity, up) * dt));
                }
                _bias[i] = bias;
                _mass[i] = EffectiveMass(_arm[i], up);
                impact = Mathf.Max(impact, -speed - speculative);
            }
            for (int i = 0; i < contacts; i++) _reach[i] = Vector3.ProjectOnPlane(_arm[i] - centre, up).magnitude;

            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.x) > Mathf.Abs(up.y) ? Vector3.up : Vector3.right).normalized, along = Vector3.Cross(up, side);
            float sideMass = EffectiveMass(centre, side), alongMass = EffectiveMass(centre, along);
            float twistMass = contacts > 1 ? 1f / Vector3.Dot(up, InverseInertia(up)) : 0f;
            float sidePush = 0f, alongPush = 0f, twist = 0f;
            for (int step = 0; step < VelocitySteps; step++)
            {
                // Friction first: what is solved last counts most, and that should be the ground holding.
                float grip = 0f, twistGrip = 0f;
                for (int i = 0; i < contacts; i++)
                {
                    grip += _push[i] * Friction;
                    twistGrip += _push[i] * _reach[i] * Friction;
                }
                Vector3 slide = PointVelocity(centre);
                float newSide = sidePush - sideMass * Vector3.Dot(slide, side), newAlong = alongPush - alongMass * Vector3.Dot(slide, along);
                float total = Mathf.Sqrt(newSide * newSide + newAlong * newAlong);
                if (total > grip)
                {
                    newSide *= grip / total;
                    newAlong *= grip / total;
                }
                Push(centre, side * (newSide - sidePush) + along * (newAlong - alongPush));
                sidePush = newSide;
                alongPush = newAlong;
                if (twistMass > 0f)
                {
                    float newTwist = Mathf.Clamp(twist - twistMass * Vector3.Dot(Spin, up), -twistGrip, twistGrip);
                    Spin += InverseInertia(up * (newTwist - twist));
                    twist = newTwist;
                }
                for (int i = 0; i < contacts; i++)
                {
                    // The ground pushes, it never pulls.
                    float push = Mathf.Max(0f, _push[i] - _mass[i] * (Vector3.Dot(PointVelocity(_arm[i]), up) + _bias[i]));
                    Push(_arm[i], up * (push - _push[i]));
                    _push[i] = push;
                }
            }
            return impact;
        }

        private bool SolvePositions(int contacts, Vector3 on, Vector3 up)
        {
            bool moved = false;
            for (int i = 0; i < contacts; i++)
            {
                Vector3 arm = Rotation * _local[i];
                float gap = Mathf.Max(Vector3.Dot(Position + arm - on, up) + Slop, -MaxPenetration);
                if (gap >= 0f) continue;
                Vector3 push = up * (-EffectiveMass(arm, up) * Baumgarte * gap);
                Position += push * _invMass;
                Turn(InverseInertia(Vector3.Cross(arm, push)));
                moved = true;
            }
            return moved;
        }

        /// <summary>The centre and two far points may not leave a tiny sphere for half a second.</summary>
        private bool RestedLongEnough(float dt)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 off = SleepPoint(i) - _sleepCentre[i];
                float far = off.magnitude, radius = _sleepRadius[i];
                if (far > radius)
                {
                    // Sphere::EncapsulatePoint
                    float grown = 0.5f * (far + radius);
                    _sleepCentre[i] += off * ((grown - radius) / far);
                    _sleepRadius[i] = radius = grown;
                }
                if (radius <= SleepVelocity * TimeBeforeSleep) continue;
                ResetSleep();
                return false;
            }
            _sleepTime += dt;
            return _sleepTime >= TimeBeforeSleep;
        }

        private void ResetSleep()
        {
            for (int i = 0; i < 3; i++)
            {
                _sleepCentre[i] = SleepPoint(i);
                _sleepRadius[i] = 0f;
            }
            _sleepTime = 0f;
        }

        /// <summary>The centre and the middle of the two faces furthest away from it.</summary>
        private Vector3 SleepPoint(int i)
        {
            if (i == 0) return Position;
            Vector3 h = HalfSize;
            int least = h.x < h.y ? (h.x < h.z ? 0 : 2) : (h.y < h.z ? 1 : 2), axis = (least + i) % 3;
            Vector3 point = Vector3.zero;
            point[axis] = h[axis];
            return Position + Rotation * point;
        }

        private Vector3 PointVelocity(Vector3 arm) => Velocity + Vector3.Cross(Spin, arm);

        private Vector3 InverseInertia(Vector3 v) => Rotation * Vector3.Scale(_invInertia, Quaternion.Inverse(Rotation) * v);

        private float EffectiveMass(Vector3 arm, Vector3 axis)
        {
            Vector3 lever = Vector3.Cross(arm, axis);
            return 1f / (_invMass + Vector3.Dot(lever, InverseInertia(lever)));
        }

        private void Push(Vector3 arm, Vector3 impulse)
        {
            Velocity += impulse * _invMass;
            Spin += InverseInertia(Vector3.Cross(arm, impulse));
        }

        /// <summary>Body::AddRotationStep</summary>
        private void Turn(Vector3 angle)
        {
            float length = angle.magnitude;
            if (length < 1e-6f) return;
            float s = Mathf.Sin(0.5f * length) / length;
            Rotation = (new Quaternion(angle.x * s, angle.y * s, angle.z * s, Mathf.Cos(0.5f * length)) * Rotation).normalized;
        }

        private static Vector3 Limit(Vector3 v, float most)
        {
            float length = v.magnitude;
            return length > most ? v * (most / length) : v;
        }
    }
}
