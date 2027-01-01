// C# port of parts of Recast and Detour (zlib licence, Copyright 2009-2010 Mikko Mononen, https://github.com/recastnavigation/recastnavigation):
// rcErodeWalkableArea, dtNavMeshQuery::findPath and findStraightPath. Altered: one layer only, and the free cells are
// joined into rectangles instead of going through contours and polygon meshes.
using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Ports.Recast
{
    /// <summary>Free cells of a level, joined into convex areas, and the shortest way through them.</summary>
    public sealed class FlightMesh
    {
        private const float HeuristicScale = 0.999f;
        /// <summary>Longest side of an area in cells. The search measures from border to border, so huge areas mislead it.</summary>
        private const int MostCells = 10;

        private struct Link { public int To; public Vector2 A, B; }

        private sealed class Node
        {
            public int Id, Parent, HeapAt;
            public Vector2 Position;
            public float Cost, Total;
            public bool Open, Closed;
        }

        private readonly int _width, _depth;
        private readonly float _cell;
        private readonly Vector2 _origin;
        private readonly int[] _areaOf;
        private readonly List<RectInt> _areas = new List<RectInt>();
        private readonly List<List<Link>> _links = new List<List<Link>>();
        private Node[] _nodes;
        private readonly List<Node> _heap = new List<Node>();
        private readonly List<int> _corridor = new List<int>();

        public int AreaCount => _areas.Count;

        /// <param name="free">Row by row; cells outside do not exist.</param>
        public FlightMesh(bool[] free, int width, int depth, float cell, Vector2 origin)
        {
            _width = width;
            _depth = depth;
            _cell = cell;
            _origin = origin;
            _areaOf = new int[free.Length];
            Join(free);
            Connect();
            _nodes = new Node[_areas.Count];
            for (int i = 0; i < _nodes.Length; i++) _nodes[i] = new Node { Id = i };
        }

        /// <summary>Takes away every cell closer than "radius" cells to something occupied or to the edge.</summary>
        public static void Erode(bool[] free, int width, int depth, int radius)
        {
            byte[] distance = new byte[free.Length];
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = x + z * width;
                    bool inside = free[i] && x > 0 && z > 0 && x < width - 1 && z < depth - 1 && free[i - 1] && free[i + 1] && free[i - width] && free[i + width];
                    distance[i] = inside ? (byte)255 : (byte)0;
                }
            }
            // Two sweeps: 2 per straight step, 3 per diagonal one. Recast reaches a diagonal through a free straight
            // neighbour; here every cell exists, so only the edge of the map limits it.
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = x + z * width;
                    if (x > 0) Nearer(distance, i, i - 1, 2);
                    if (x > 0 && z > 0) Nearer(distance, i, i - width - 1, 3);
                    if (z > 0) Nearer(distance, i, i - width, 2);
                    if (z > 0 && x < width - 1) Nearer(distance, i, i - width + 1, 3);
                }
            }
            for (int z = depth - 1; z >= 0; z--)
            {
                for (int x = width - 1; x >= 0; x--)
                {
                    int i = x + z * width;
                    if (x < width - 1) Nearer(distance, i, i + 1, 2);
                    if (x < width - 1 && z < depth - 1) Nearer(distance, i, i + width + 1, 3);
                    if (z < depth - 1) Nearer(distance, i, i + width, 2);
                    if (z < depth - 1 && x > 0) Nearer(distance, i, i + width - 1, 3);
                }
            }
            for (int i = 0; i < free.Length; i++) if (distance[i] < radius * 2) free[i] = false;
        }

        private static void Nearer(byte[] distance, int at, int from, int step)
        {
            int through = Mathf.Min(distance[from] + step, 255);
            if (through < distance[at]) distance[at] = (byte)through;
        }

        public bool IsFree(Vector2 place) => AreaAt(place) >= 0;

        private int AreaAt(Vector2 place)
        {
            int x = Mathf.FloorToInt((place.x - _origin.x) / _cell), z = Mathf.FloorToInt((place.y - _origin.y) / _cell);
            return x < 0 || z < 0 || x >= _width || z >= _depth ? -1 : _areaOf[x + z * _width];
        }

        /// <summary>Corners of the shortest way, both ends included. False if there is none.</summary>
        public bool FindPath(Vector2 from, Vector2 to, List<Vector2> path)
        {
            path.Clear();
            int start = AreaAt(from), end = AreaAt(to);
            if (start < 0 || end < 0 || !FindCorridor(start, end, from, to)) return false;
            Straighten(from, to, path);
            return true;
        }

        // ------------------------------------------------------------------ areas

        private void Join(bool[] free)
        {
            System.Array.Fill(_areaOf, -1);
            for (int z = 0; z < _depth; z++)
            {
                for (int x = 0; x < _width; x++)
                {
                    if (!Vacant(free, x, z)) continue;
                    int w = 1, d = 1;
                    while (w < MostCells && x + w < _width && Vacant(free, x + w, z)) w++;
                    while (d < MostCells && z + d < _depth && RowVacant(free, x, z + d, w)) d++;
                    for (int k = z; k < z + d; k++) for (int i = x; i < x + w; i++) _areaOf[i + k * _width] = _areas.Count;
                    _areas.Add(new RectInt(x, z, w, d));
                }
            }
        }

        private bool Vacant(bool[] free, int x, int z) => free[x + z * _width] && _areaOf[x + z * _width] < 0;

        private bool RowVacant(bool[] free, int x, int z, int w)
        {
            for (int i = x; i < x + w; i++) if (!Vacant(free, i, z)) return false;
            return true;
        }

        private void Connect()
        {
            for (int i = 0; i < _areas.Count; i++) _links.Add(new List<Link>());
            for (int i = 0; i < _areas.Count; i++)
            {
                RectInt r = _areas[i];
                for (int z = r.yMin; z < r.yMax && r.xMax < _width;)
                {
                    int other = _areaOf[r.xMax + z * _width], from = z;
                    while (z < r.yMax && _areaOf[r.xMax + z * _width] == other) z++;
                    if (other >= 0) Link2(i, other, Corner(r.xMax, from), Corner(r.xMax, z));
                }
                for (int x = r.xMin; x < r.xMax && r.yMax < _depth;)
                {
                    int other = _areaOf[x + r.yMax * _width], from = x;
                    while (x < r.xMax && _areaOf[x + r.yMax * _width] == other) x++;
                    if (other >= 0) Link2(i, other, Corner(from, r.yMax), Corner(x, r.yMax));
                }
            }
        }

        private void Link2(int a, int b, Vector2 p, Vector2 q)
        {
            _links[a].Add(new Link { To = b, A = p, B = q });
            _links[b].Add(new Link { To = a, A = p, B = q });
        }

        private Vector2 Corner(int x, int z) => _origin + new Vector2(x, z) * _cell;

        // ------------------------------------------------------------------ findPath

        private bool FindCorridor(int start, int end, Vector2 from, Vector2 to)
        {
            _corridor.Clear();
            _heap.Clear();
            foreach (Node node in _nodes) node.Open = node.Closed = false;
            Node first = _nodes[start];
            first.Position = from;
            first.Parent = -1;
            first.Cost = 0f;
            first.Total = Vector2.Distance(from, to) * HeuristicScale;
            Push(first);
            while (_heap.Count > 0)
            {
                Node best = Pop();
                best.Closed = true;
                if (best.Id == end) break;
                foreach (Link link in _links[best.Id])
                {
                    if (link.To == best.Parent) continue;
                    Node next = _nodes[link.To];
                    bool known = next.Open || next.Closed;
                    // A place keeps the middle of the first border it was reached through.
                    if (!known) next.Position = (link.A + link.B) * 0.5f;
                    float cost = best.Cost + Vector2.Distance(best.Position, next.Position), ahead = Vector2.Distance(next.Position, to);
                    if (link.To == end) cost += ahead;
                    float total = link.To == end ? cost : cost + ahead * HeuristicScale;
                    if (known && total >= next.Total) continue;
                    next.Parent = best.Id;
                    next.Closed = false;
                    next.Cost = cost;
                    next.Total = total;
                    if (next.Open) Rise(next.HeapAt, next);
                    else Push(next);
                }
            }
            if (!_nodes[end].Closed) return false;
            for (int i = end; i >= 0; i = _nodes[i].Parent) _corridor.Add(i);
            _corridor.Reverse();
            return true;
        }

        private void Push(Node node)
        {
            node.Open = true;
            _heap.Add(node);
            Rise(_heap.Count - 1, node);
        }

        private Node Pop()
        {
            Node top = _heap[0], last = _heap[_heap.Count - 1];
            top.Open = false;
            _heap.RemoveAt(_heap.Count - 1);
            if (_heap.Count == 0) return top;
            // dtNodeQueue::trickleDown
            int i = 0, child = 1;
            while (child < _heap.Count)
            {
                if (child + 1 < _heap.Count && _heap[child].Total > _heap[child + 1].Total) child++;
                Put(i, _heap[child]);
                i = child;
                child = i * 2 + 1;
            }
            Rise(i, last);
            return top;
        }

        private void Rise(int i, Node node)
        {
            while (i > 0 && _heap[(i - 1) / 2].Total > node.Total)
            {
                Put(i, _heap[(i - 1) / 2]);
                i = (i - 1) / 2;
            }
            Put(i, node);
        }

        private void Put(int i, Node node)
        {
            _heap[i] = node;
            node.HeapAt = i;
        }

        // ------------------------------------------------------------------ findStraightPath

        private void Straighten(Vector2 from, Vector2 to, List<Vector2> path)
        {
            path.Add(from);
            Vector2 apex = from, left = from, right = from;
            int leftIndex = 0, rightIndex = 0;
            for (int i = 0; i < _corridor.Count; i++)
            {
                Vector2 nextLeft = to, nextRight = to;
                if (i + 1 < _corridor.Count) Border(_corridor[i], _corridor[i + 1], out nextLeft, out nextRight);

                if (TriArea(apex, right, nextRight) <= 0f)
                {
                    if (apex == right || TriArea(apex, left, nextRight) > 0f)
                    {
                        right = nextRight;
                        rightIndex = i;
                    }
                    else
                    {
                        apex = right = left;
                        Append(path, apex);
                        i = rightIndex = leftIndex;
                        continue;
                    }
                }
                if (TriArea(apex, left, nextLeft) >= 0f)
                {
                    if (apex == left || TriArea(apex, right, nextLeft) < 0f)
                    {
                        left = nextLeft;
                        leftIndex = i;
                    }
                    else
                    {
                        apex = left = right;
                        Append(path, apex);
                        i = leftIndex = rightIndex;
                    }
                }
            }
            Append(path, to);
        }

        private static void Append(List<Vector2> path, Vector2 point)
        {
            if (path[path.Count - 1] != point) path.Add(point);
        }

        private void Border(int from, int to, out Vector2 left, out Vector2 right)
        {
            foreach (Link link in _links[from])
            {
                if (link.To != to) continue;
                bool across = link.A.x == link.B.x; // the border runs along z, so the way leads along x
                bool forward = across ? _areas[to].xMin >= _areas[from].xMax : _areas[to].yMin >= _areas[from].yMax;
                // A lies at the smaller coordinate. Heading up (+z) the right side is +x, heading right (+x) it is -z.
                bool rightIsA = across == forward;
                left = rightIsA ? link.B : link.A;
                right = rightIsA ? link.A : link.B;
                return;
            }
            left = right = Vector2.zero;
        }

        /// <summary>dtTriArea2D: positive when c lies to the right of the line from a to b.</summary>
        private static float TriArea(Vector2 a, Vector2 b, Vector2 c) => (c.x - a.x) * (b.y - a.y) - (b.x - a.x) * (c.y - a.y);
    }
}
