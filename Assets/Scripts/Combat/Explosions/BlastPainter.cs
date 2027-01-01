using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Lets something else draw the fire and smoke of an explosion instead of the particles. The
    /// ExplosionDirector asks here first; with nobody registered everything looks as before.
    /// </summary>
    public static class BlastPainter
    {
        /// <summary>
        /// Draws the blast and returns the profile of what is left for the particles, or null to leave all of it to them.
        /// "normal" is zero in the air.
        /// </summary>
        public delegate ExplosionProfile Painter(ExplosionProfile profile, Vector3 position, Vector3 normal, Vector3 velocity, BlastLights lights, Craters craters);

        public static Painter Paint;

        /// <summary>Static fields survive Play, because the domain is not reloaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Paint = null;
        }
    }
}
