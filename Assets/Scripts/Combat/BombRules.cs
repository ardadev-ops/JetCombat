using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>How the atomic bomb falls and how far it kills. No drawing, no scene objects.</summary>
    public static class BombRules
    {
        /// <summary>The bomb is pushed ahead of the jet, so the pilot sees the hit in front and can turn away (m/s).</summary>
        public const float Push = 120f;
        public const float LongestFall = 40f;
        private const float LookStep = 0.25f;

        public static Vector3 Release(Vector3 jetVelocity, Vector3 forward)
        {
            return jetVelocity + forward * Push;
        }

        /// <summary>Follows the fall until something solid is in the way. Drones do not stop a bomb.</summary>
        public static bool Predict(Vector3 position, Vector3 velocity, out RaycastHit hit, out float seconds)
        {
            for (seconds = 0f; seconds < LongestFall; seconds += LookStep)
            {
                Vector3 step = Ballistics.Step(ref velocity, LookStep);
                if (Blocked(position, step, out hit))
                {
                    seconds += LookStep * hit.distance / Mathf.Max(0.01f, step.magnitude);
                    return true;
                }
                position += step;
            }
            hit = default;
            return false;
        }

        public static bool Blocked(Vector3 from, Vector3 step, out RaycastHit hit)
        {
            return Physics.Raycast(from, step.normalized, out hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PracticeTarget>() == null;
        }

        /// <summary>True once the pressure wave has reached a place within the deadly radius.</summary>
        public static bool Reaches(float distance, float age, float deadlyRadius)
        {
            return distance <= deadlyRadius && distance <= age * BlastWaves.Speed;
        }
    }
}
