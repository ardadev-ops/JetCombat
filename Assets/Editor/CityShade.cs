using System.Collections.Generic;
using System.Threading.Tasks;
using JetWars.Rendering;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Roof heights of a whole town on a grid, and the view from any place between them up to the sky.</summary>
    internal sealed class CityShade
    {
        private const float Cell = 3f, Reach = 150f, Step = 4f;
        private const int FlatDirections = 12, WallDirections = 7;

        private readonly float[] _roofs;
        private readonly int _width, _depth;
        private readonly Vector2 _corner;

        public CityShade(Vector2 townSize)
        {
            _corner = -townSize * 0.5f - Vector2.one * 20f;
            _width = Mathf.CeilToInt((townSize.x + 40f) / Cell);
            _depth = Mathf.CeilToInt((townSize.y + 40f) / Cell);
            _roofs = new float[_width * _depth];
        }

        /// <summary>Enters a triangle if it faces up; walls follow from the roofs they carry.</summary>
        public void AddRoof(Vector3 a, Vector3 b, Vector3 c)
        {
            float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
            // Clockwise from above = facing up.
            if (area > -0.5f) return;
            int x0 = Column(Mathf.Min(a.x, b.x, c.x)), x1 = Column(Mathf.Max(a.x, b.x, c.x));
            int z0 = Row(Mathf.Min(a.z, b.z, c.z)), z1 = Row(Mathf.Max(a.z, b.z, c.z));
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float px = _corner.x + (x + 0.5f) * Cell, pz = _corner.y + (z + 0.5f) * Cell;
                    float u = ((b.x - px) * (c.z - pz) - (c.x - px) * (b.z - pz)) / area;
                    float v = ((c.x - px) * (a.z - pz) - (a.x - px) * (c.z - pz)) / area;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    int i = z * _width + x;
                    _roofs[i] = Mathf.Max(_roofs[i], a.y * u + b.y * v + c.y * (1f - u - v));
                }
            }
        }

        private int Column(float x) => Mathf.Clamp((int)((x - _corner.x) / Cell), 0, _width - 1);
        private int Row(float z) => Mathf.Clamp((int)((z - _corner.y) / Cell), 0, _depth - 1);

        private float Roof(float x, float z)
        {
            float cx = (x - _corner.x) / Cell, cz = (z - _corner.y) / Cell;
            return cx < 0f || cz < 0f || cx >= _width || cz >= _depth ? 0f : _roofs[(int)cz * _width + (int)cx];
        }

        /// <param name="places">Where each corner looks up from; y is the foot of its wall.</param>
        /// <param name="facings">Horizontal direction of its wall, zero for level ground and roofs.</param>
        public Color32[] Colors(List<Vector3> places, List<Vector2> facings, List<int> houses)
        {
            Color32[] colors = new Color32[places.Count];
            Parallel.For(0, colors.Length, i =>
            {
                Look(places[i], facings[i], out float roofs, out float gap);
                colors[i] = StreetShade.Pack(roofs, gap, houses[i]);
            });
            return colors;
        }

        private void Look(Vector3 from, Vector2 facing, out float roofs, out float gap)
        {
            bool wall = facing.sqrMagnitude > 0.5f;
            int directions = wall ? WallDirections : FlatDirections;
            float hidden = 0f, height = 0f, total = 0f;
            for (int k = 0; k < directions; k++)
            {
                float angle = wall ? ((k + 0.5f) / directions - 0.5f) * Mathf.PI : (k + 0.5f) / directions * Mathf.PI * 2f;
                float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle), weight = wall ? cos : 1f;
                Vector2 way = wall ? new Vector2(facing.x * cos - facing.y * sin, facing.x * sin + facing.y * cos) : new Vector2(cos, sin);
                float steepest = 0f, top = 0f;
                // Below a balcony or the pod of a tower: what hangs above is no wall next door.
                bool under = Roof(from.x, from.z) - from.y > 1.5f;
                for (float far = Step; far < Reach; far += Step)
                {
                    float rise = Roof(from.x + way.x * far, from.z + way.y * far) - from.y;
                    if (rise < 1.5f) under = false;
                    if (under || rise < 1.5f || rise <= steepest * far) continue;
                    steepest = rise / far;
                    top = rise;
                }
                float share = steepest / Mathf.Sqrt(1f + steepest * steepest) * weight;
                hidden += share;
                height += top * share;
                total += weight;
            }
            roofs = 0f;
            gap = StreetShade.WidestGap;
            if (hidden < 0.02f * total) return;
            float over = height / hidden;
            gap = StreetShade.Gap(ref over, 1f - hidden / total);
            roofs = from.y + over;
        }
    }
}
