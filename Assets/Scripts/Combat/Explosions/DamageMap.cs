using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Memory of the world: where something blew up, how far it reaches and how hard it was. Pure
    /// bookkeeping without drawing. A coarse grid tells which entries matter at a place, so nobody
    /// has to look at all of them. Entries stay until Play ends; only when all are taken does the
    /// smallest one make room.
    /// </summary>
    public sealed class DamageMap
    {
        public const int Capacity = 128, Cells = 96, PerCell = 8;
        /// <summary>Light soot lies out to this many radii.</summary>
        public const float Fallout = 1.5f;
        /// <summary>A further hit closer than this share of the radius deepens the old damage.</summary>
        private const float SamePlace = 0.3f, Growth = 1.06f, MostGrowth = 1.4f;

        /// <summary>Place, radius in metres.</summary>
        public readonly Vector4[] Places = new Vector4[Capacity];
        /// <summary>Strength 0..1, time of the hit, time it last caught fire, radius at the first hit.</summary>
        public readonly Vector4[] Hits = new Vector4[Capacity];
        /// <summary>Entry number + 1, or 0 for none. Two blocks of four bytes per cell, side by side in a row.</summary>
        public readonly byte[] Grid = new byte[Cells * Cells * PerCell];

        private readonly float _half;

        public DamageMap(float halfSize)
        {
            _half = halfSize;
        }

        public int Count { get; private set; }
        public float HalfSize => _half;
        public float CellSize => _half * 2f / Cells;

        /// <summary>Remembers a blast and returns its entry.</summary>
        public int Add(Vector3 place, float radius, float strength, float time)
        {
            int entry = Same(place, radius);
            if (entry >= 0)
            {
                // The trees there have already fallen, so the time of the first hit stays.
                float first = Hits[entry].w;
                Places[entry].w = Mathf.Min(Places[entry].w * Growth, first * MostGrowth);
                Hits[entry].x = Mathf.Max(Hits[entry].x, strength);
                Hits[entry].z = time;
            }
            else
            {
                entry = Count < Capacity ? Count++ : Smallest();
                Places[entry] = new Vector4(place.x, place.y, place.z, radius);
                Hits[entry] = new Vector4(Mathf.Clamp01(strength), time, time, radius);
            }
            BuildGrid();
            return entry;
        }

        public void Clear()
        {
            Count = 0;
            System.Array.Clear(Grid, 0, Grid.Length);
        }

        /// <summary>How destroyed a place is: 1 = core, 0 = untouched.</summary>
        public float At(Vector3 place)
        {
            int cell = Cell(place.x, place.z);
            if (cell < 0) return 0f;
            float most = 0f;
            for (int i = 0; i < PerCell; i++)
            {
                int entry = Grid[cell + i] - 1;
                if (entry < 0) break;
                Vector4 p = Places[entry];
                float share = (place - new Vector3(p.x, p.y, p.z)).magnitude / (p.w * Fallout);
                most = Mathf.Max(most, Hits[entry].x * Mathf.Clamp01(1f - share));
            }
            return most;
        }

        private int Same(Vector3 place, float radius)
        {
            for (int i = 0; i < Count; i++)
            {
                Vector4 p = Places[i];
                if (p.w < radius * 0.8f) continue;
                if ((place - new Vector3(p.x, p.y, p.z)).magnitude < p.w * SamePlace) return i;
            }
            return -1;
        }

        private int Smallest()
        {
            int entry = 0;
            for (int i = 1; i < Count; i++)
            {
                float difference = Places[i].w - Places[entry].w;
                if (difference < 0f || (difference == 0f && Hits[i].y < Hits[entry].y)) entry = i;
            }
            return entry;
        }

        /// <summary>First byte of the cell, -1 outside the world.</summary>
        private int Cell(float x, float z)
        {
            int cx = Mathf.FloorToInt((x + _half) / CellSize), cz = Mathf.FloorToInt((z + _half) / CellSize);
            return cx < 0 || cz < 0 || cx >= Cells || cz >= Cells ? -1 : (cz * Cells + cx) * PerCell;
        }

        private void BuildGrid()
        {
            System.Array.Clear(Grid, 0, Grid.Length);
            for (int i = 0; i < Count; i++)
            {
                Vector4 p = Places[i];
                float reach = p.w * Fallout;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - reach + _half) / CellSize)), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((p.x + reach + _half) / CellSize));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((p.z - reach + _half) / CellSize)), z1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((p.z + reach + _half) / CellSize));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) Enter((z * Cells + x) * PerCell, i);
            }
        }

        private void Enter(int cell, int entry)
        {
            int weakest = cell;
            for (int i = cell; i < cell + PerCell; i++)
            {
                if (Grid[i] == 0)
                {
                    Grid[i] = (byte)(entry + 1);
                    return;
                }
                if (Places[Grid[i] - 1].w < Places[Grid[weakest] - 1].w) weakest = i;
            }
            if (Places[entry].w > Places[Grid[weakest] - 1].w) Grid[weakest] = (byte)(entry + 1);
        }
    }
}
