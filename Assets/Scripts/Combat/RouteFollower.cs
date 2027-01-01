using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Follows a line of corners by aiming at a point that runs ahead on it, so turns are round.</summary>
    public sealed class RouteFollower
    {
        public readonly List<Vector2> Path = new List<Vector2>();
        private int _leg;

        public bool IsDone => _leg >= Path.Count - 1;

        public void Restart()
        {
            _leg = 0;
        }

        /// <summary>The point "ahead" metres further on the line than the place closest to "position".</summary>
        public Vector2 Aim(Vector2 position, float ahead)
        {
            if (IsDone) return Path.Count > 0 ? Path[Path.Count - 1] : position;
            float along = Along(_leg, position, out float length);
            while (along >= length)
            {
                _leg++;
                if (IsDone) return Path[Path.Count - 1];
                along = Along(_leg, position, out length);
            }
            float left = along + ahead;
            for (int i = _leg; i < Path.Count - 1; i++)
            {
                float leg = Vector2.Distance(Path[i], Path[i + 1]);
                if (left <= leg) return Path[i] + (Path[i + 1] - Path[i]) * (left / leg);
                left -= leg;
            }
            return Path[Path.Count - 1];
        }

        private float Along(int leg, Vector2 position, out float length)
        {
            Vector2 way = Path[leg + 1] - Path[leg];
            length = way.magnitude;
            return length > 0.01f ? Mathf.Max(0f, Vector2.Dot(position - Path[leg], way) / length) : length;
        }
    }
}
