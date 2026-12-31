using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>How unguided rounds fly: straight, but pulled down by gravity.</summary>
    public static class Ballistics
    {
        public const float Gravity = 9.81f;

        /// <summary>Movement during one frame. Exact, so rounds land in the same place at every frame rate.</summary>
        public static Vector3 Step(ref Vector3 velocity, float dt)
        {
            Vector3 step = velocity * dt + Vector3.down * (0.5f * Gravity * dt * dt);
            velocity += Vector3.down * (Gravity * dt);
            return step;
        }

        /// <summary>Point to fire at so that the falling round passes through the aim point.</summary>
        public static Vector3 CompensateDrop(Vector3 muzzle, Vector3 aimPoint, float speed)
        {
            float time = (aimPoint - muzzle).magnitude / Mathf.Max(1f, speed);
            return aimPoint + Vector3.up * (0.5f * Gravity * time * time);
        }
    }
}
