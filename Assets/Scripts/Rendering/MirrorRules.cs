using UnityEngine;

namespace JetWars.Rendering
{
    /// <summary>When the water shows a mirror image of the world, and from where that image is taken.</summary>
    public static class MirrorRules
    {
        /// <summary>From high up the water shows mostly itself; the image fades into the plain sky between these heights (m).</summary>
        public const float FullBelow = 200f, GoneAbove = 400f;
        /// <summary>Water farther away than this is only a thin line (m).</summary>
        public const float FullWithin = 3000f, GoneBeyond = 4000f;

        /// <summary>Share of the mirror image in the reflection, 0 = do not draw it at all.</summary>
        public static float Strength(float heightAboveWater, float distanceToWater)
        {
            if (heightAboveWater <= 0.5f) return 0f;
            return Mathf.Clamp01((GoneAbove - heightAboveWater) / (GoneAbove - FullBelow))
                 * Mathf.Clamp01((GoneBeyond - distanceToWater) / (GoneBeyond - FullWithin));
        }

        /// <summary>Distance from the eye to the nearest water in view, infinite if none is in view.</summary>
        public static float NearestInView(Plane[] view, Bounds[] water, Vector3 eye)
        {
            float nearest = float.PositiveInfinity;
            if (water == null) return nearest;
            for (int i = 0; i < water.Length; i++)
            {
                float distance = water[i].SqrDistance(eye);
                if (distance < nearest && GeometryUtility.TestPlanesAABB(view, water[i])) nearest = distance;
            }
            return float.IsInfinity(nearest) ? nearest : Mathf.Sqrt(nearest);
        }

        /// <summary>
        /// The eye below the surface. Its picture is upright and upside down at once (top and bottom swapped),
        /// so it stays an ordinary camera and triangles keep their front sides.
        /// </summary>
        public static void Place(Vector3 eye, Quaternion rotation, float waterHeight, out Vector3 position, out Quaternion mirrored)
        {
            position = new Vector3(eye.x, 2f * waterHeight - eye.y, eye.z);
            Vector3 forward = rotation * Vector3.forward, up = rotation * Vector3.up;
            forward.y = -forward.y;
            up.y = -up.y;
            mirrored = Quaternion.LookRotation(forward, -up);
        }
    }
}
