using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>Load factor from what the jet really flew: curvature of the path plus gravity.</summary>
    public static class PathLoad
    {
        /// <param name="level">Attitude without bank (heading and pitch only).</param>
        /// <param name="inverted">True while the jet flies on its back.</param>
        /// <param name="arcadeFactor">1 = true value; higher values scale the curvature down for display.</param>
        /// <returns>1 in straight flight, negative while pushing the nose down hard.</returns>
        public static float Measure(Vector3 before, Vector3 after, float dt, Quaternion level, bool inverted, float arcadeFactor)
        {
            if (dt <= 0f || after.sqrMagnitude < 1f) return 1f;
            Vector3 path = after.normalized;
            Vector3 acceleration = (after - before) * (1f / dt);
            // Thrust and drag act along the path and press nobody into the seat.
            Vector3 curve = (acceleration - path * Vector3.Dot(acceleration, path)) * (1f / Mathf.Max(1f, arcadeFactor));
            Vector3 weight = Vector3.up * FlightEnvelope.Gravity;
            Vector3 load = curve + weight - path * Vector3.Dot(weight, path);

            float vertical = Vector3.Dot(load, level * Vector3.up) * (inverted ? -1f : 1f) / FlightEnvelope.Gravity;
            float sideways = Vector3.Dot(load, level * Vector3.right) / FlightEnvelope.Gravity;
            float size = Mathf.Sqrt(vertical * vertical + sideways * sideways);
            return vertical < -Mathf.Abs(sideways) ? -size : size;
        }
    }
}
