using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Lets something else draw the fire and smoke of an explosion instead of the particles. The
    /// ExplosionDirector asks here first; with nobody registered everything looks as before. Also
    /// keeps smoke from being born at impossible places, and says in the Console who wanted that.
    /// </summary>
    public static class BlastPainter
    {
        /// <summary>
        /// Draws the blast and returns the profile of what is left for the particles, or null to leave all of it to them.
        /// "normal" is zero in the air.
        /// </summary>
        public delegate ExplosionProfile Painter(ExplosionProfile profile, Vector3 position, Vector3 normal, Vector3 velocity, BlastLights lights, Craters craters);

        private const float FarAway = 1e6f, Fastest = 1e5f; // metres, metres per second: far more than any bomb needs
        private const int MostReports = 5;
        private static int _reports;

        public static Painter Paint;

        /// <summary>Static fields survive Play, because the domain is not reloaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Paint = null;
            _reports = 0;
        }

        /// <summary>Whether a particle may be born like this. One that is not a number makes Unity report errors without end.</summary>
        public static bool Allows(Vector3 position, Vector3 velocity, float size, float lifetime)
        {
            // Comparisons with "not a number" are always false, so these catch it as well.
            if (Within(position, FarAway) && Within(velocity, Fastest) && size >= 0f && size < FarAway && lifetime >= 0f && lifetime < FarAway) return true;
            Report("Teilchen", position, size);
            return false;
        }

        /// <summary>A smoke tower divides by its height, so 0 is not allowed either.</summary>
        public static bool AllowsTower(Vector3 foot, float height)
        {
            if (Within(foot, FarAway) && height > 0f && height < FarAway) return true;
            Report("Rauchsäule", foot, height);
            return false;
        }

        private static bool Within(Vector3 v, float most)
        {
            return Mathf.Abs(v.x) < most && Mathf.Abs(v.y) < most && Mathf.Abs(v.z) < most;
        }

        private static void Report(string what, Vector3 place, float size)
        {
            if (_reports >= MostReports) return;
            _reports++;
            StringBuilder path = new StringBuilder();
            StackTrace stack = new StackTrace(2, false);
            for (int i = 0; i < Mathf.Min(6, stack.FrameCount); i++)
            {
                System.Reflection.MethodBase method = stack.GetFrame(i).GetMethod();
                if (method == null || method.DeclaringType == null) continue;
                path.Append(path.Length > 0 ? " < " : "").Append(method.DeclaringType.Name).Append('.').Append(method.Name);
            }
            UnityEngine.Debug.LogWarning("[JetWars] " + what + " mit ungültigen Zahlen verhindert: Ort " + place + ", Größe " + size + "\nAufruf: " + path);
        }
    }
}
