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

        /// <summary>True when a straight step of the given length passes the target within the radius.</summary>
        public static bool PassesWithin(Vector3 direction, float stepLength, Vector3 toTarget, float radius)
        {
            float along = Mathf.Clamp(Vector3.Dot(toTarget, direction), 0f, stepLength);
            return (toTarget - direction * along).sqrMagnitude < radius * radius;
        }
    }
}
