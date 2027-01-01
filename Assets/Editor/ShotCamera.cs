using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Finds a place for the camera from which nothing stands in front of the subject.</summary>
    internal static class ShotCamera
    {
        /// <summary>Least height above ground or roofs (metres).</summary>
        public const float Clearance = 15f;
        // Trees have no colliders. Nothing that grows in the world is taller than this (metres).
        private const float Trees = 24f;

        /// <summary>
        /// The wanted place, or the nearest one around the subject with a clear view of a point
        /// "aimHeight" above it. Turns a little further each time and climbs if no side is free.
        /// </summary>
        public static Vector3 ClearView(Vector3 subject, Vector3 offset, float aimHeight)
        {
            for (float climb = 0f; climb <= 120f; climb += 20f)
            {
                for (int turn = 0; turn < 24; turn++)
                {
                    float angle = (turn + 1) / 2 * 15f * (turn % 2 == 0 ? 1f : -1f);
                    Vector3 eye = subject + Quaternion.Euler(0f, angle, 0f) * offset + Vector3.up * climb;
                    eye.y = Mathf.Max(eye.y, Ground(eye) + Trees + Clearance);
                    if (Clear(eye, subject + Vector3.up * aimHeight)) return eye;
                }
            }
            return subject + offset + Vector3.up * 200f;
        }

        /// <summary>The line of sight stays above the tree tops, except for the last stretch at the subject.</summary>
        private static bool Clear(Vector3 eye, Vector3 aim)
        {
            if (Physics.Linecast(eye, aim, ~0, QueryTriggerInteraction.Ignore)) return false;
            for (float share = 0f; share < 0.75f; share += 0.05f)
            {
                Vector3 at = Vector3.Lerp(eye, aim, share);
                if (at.y < Ground(at) + Trees) return false;
            }
            return true;
        }

        private static float Ground(Vector3 place)
        {
            return ExplosionShots.Hit(new Vector3(place.x, 1500f, place.z), Vector3.down, out RaycastHit hit) ? hit.point.y : 0f;
        }
    }
}
