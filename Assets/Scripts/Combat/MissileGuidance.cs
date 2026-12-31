using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Steering rules of a homing missile, separate from launching, effects and hits.</summary>
    public static class MissileGuidance
    {
        /// <summary>A target further off the nose than this has been overshot (degrees).</summary>
        public const float MaxOffBoresight = 110f;

        /// <summary>
        /// Turns the flight direction towards the point where missile and target meet, limited by the
        /// turn rate. Returns false when the target has been overshot; the direction then stays as it is.
        /// </summary>
        public static bool TrySteer(ref Vector3 direction, Vector3 toTarget, Vector3 targetVelocity, float speed, float turnRateDegrees, float dt)
        {
            if (Vector3.Angle(direction, toTarget) > MaxOffBoresight) return false;
            float time = toTarget.magnitude / Mathf.Max(1f, speed);
            Vector3 lead = toTarget + targetVelocity * time;
            direction = Vector3.RotateTowards(direction, lead.normalized, turnRateDegrees * Mathf.Deg2Rad * dt, 0f).normalized;
            return true;
        }

        /// <summary>
        /// Turn rate a missile can hold at this speed (deg/s): the same load factor allows tight turns
        /// when slow and only wide ones when fast.
        /// </summary>
        public static float TurnRateAt(float speed, float maxLoadG, float limitDegrees)
        {
            return Mathf.Min(limitDegrees, maxLoadG * 9.81f / Mathf.Max(1f, speed) * Mathf.Rad2Deg);
        }

        /// <summary>True when a straight step of the given length passes the target within the radius.</summary>
        public static bool PassesWithin(Vector3 direction, float stepLength, Vector3 toTarget, float radius)
        {
            return (toTarget - ClosestApproach(direction, stepLength, toTarget)).sqrMagnitude < radius * radius;
        }

        /// <summary>Offset from the step's start to its closest point to the target; the fuse fires there.</summary>
        public static Vector3 ClosestApproach(Vector3 direction, float stepLength, Vector3 toTarget)
        {
            return direction * Mathf.Clamp(Vector3.Dot(toTarget, direction), 0f, stepLength);
        }
    }
}
