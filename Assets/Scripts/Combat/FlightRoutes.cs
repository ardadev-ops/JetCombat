using System.Collections.Generic;
using System.Threading.Tasks;
using JetWars.Ports.Recast;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Map of the free air between towers and hills at one height, for drones that flee. Felt out with
    /// rays spread over the first seconds of play; until it is ready there are simply no routes.
    /// </summary>
    public sealed class FlightRoutes : MonoBehaviour
    {
        /// <summary>Height of the routes (metres): between the towers, above ordinary roofs.</summary>
        public const float Level = 230f;
        private const float Half = 4500f, Cell = 30f, Top = 620f, Margin = 25f;
        private const int Side = 300, RaysPerFrame = 900, CoverReach = 7;

        private readonly bool[] _free = new bool[Side * Side];
        private readonly byte[] _cover = new byte[Side * Side];
        private Task<FlightMesh> _work;
        private FlightMesh _mesh;
        private int _felt;

        public bool IsReady => _mesh != null;

        private void Update()
        {
            if (_mesh != null) return;
            if (_work != null)
            {
                if (!_work.IsCompleted) return;
                if (_work.Status == TaskStatus.RanToCompletion) _mesh = _work.Result;
                else Debug.LogException(_work.Exception);
                enabled = false;
                return;
            }
            int end = Mathf.Min(_felt + RaysPerFrame, _free.Length);
            for (; _felt < end; _felt++)
            {
                Vector2 place = Place(_felt);
                _free[_felt] = !Physics.SphereCast(new Vector3(place.x, Top, place.y), Cell * 0.6f, Vector3.down, out RaycastHit hit, Top - Level + Margin, ~0, QueryTriggerInteraction.Ignore)
                    || Flies(hit.collider);
            }
            if (_felt == _free.Length) _work = Task.Run(Build);
        }

        /// <summary>Drones and the jet are no obstacles that stay.</summary>
        public static bool Flies(Collider collider)
        {
            return collider.attachedRigidbody != null || collider.GetComponentInParent<PracticeTarget>() != null;
        }

        private FlightMesh Build()
        {
            MeasureCover(_free, _cover, Side);
            FlightMesh.Erode(_free, Side, Side, 1);
            return new FlightMesh(_free, Side, Side, Cell, new Vector2(-Half, -Half));
        }

        /// <summary>How many occupied cells stand around each one: the more, the better a place to hide.</summary>
        public static void MeasureCover(bool[] free, byte[] cover, int side)
        {
            int[] sums = new int[(side + 1) * (side + 1)];
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int at = (z + 1) * (side + 1) + x + 1;
                    sums[at] = sums[at - 1] + sums[at - side - 1] - sums[at - side - 2] + (free[z * side + x] ? 0 : 1);
                }
            }
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int x0 = Mathf.Max(0, x - CoverReach), x1 = Mathf.Min(side, x + CoverReach + 1), z0 = Mathf.Max(0, z - CoverReach), z1 = Mathf.Min(side, z + CoverReach + 1);
                    int count = sums[z1 * (side + 1) + x1] - sums[z0 * (side + 1) + x1] - sums[z1 * (side + 1) + x0] + sums[z0 * (side + 1) + x0];
                    cover[z * side + x] = (byte)Mathf.Min(255, count);
                }
            }
        }

        /// <summary>A way from a drone to a place between towers, away from its hunter. False if there is none nearby.</summary>
        public bool FindEscape(Vector3 from, Vector3 hunter, List<Vector2> path)
        {
            path.Clear();
            if (_mesh == null || !Nearest(new Vector2(from.x, from.z), out Vector2 start)) return false;
            Vector2 away = (new Vector2(from.x - hunter.x, from.z - hunter.z)).normalized;
            float best = 0f;
            Vector2 refuge = start;
            for (int i = 0; i < 40; i++)
            {
                Vector2 side = Random.insideUnitCircle.normalized, place = start + side * Random.Range(600f, 1700f);
                int cell = CellAt(place);
                // At least four cells with something tall, or there is nothing to hide behind.
                if (cell < 0 || !_free[cell] || _cover[cell] < 4) continue;
                float worth = _cover[cell] * (1f + 0.6f * Vector2.Dot(side, away));
                if (worth <= best) continue;
                best = worth;
                refuge = place;
            }
            return best > 0f && _mesh.FindPath(start, refuge, path);
        }

        private bool Nearest(Vector2 place, out Vector2 free)
        {
            free = place;
            int cell = CellAt(place);
            if (cell < 0) return false;
            if (_free[cell]) return true;
            for (int reach = 1; reach <= 4; reach++)
            {
                for (int z = -reach; z <= reach; z++)
                {
                    for (int x = -reach; x <= reach; x++)
                    {
                        int other = CellAt(place + new Vector2(x, z) * Cell);
                        if (other < 0 || !_free[other]) continue;
                        free = Place(other);
                        return true;
                    }
                }
            }
            return false;
        }

        private static int CellAt(Vector2 place)
        {
            int x = Mathf.FloorToInt((place.x + Half) / Cell), z = Mathf.FloorToInt((place.y + Half) / Cell);
            return x < 0 || z < 0 || x >= Side || z >= Side ? -1 : z * Side + x;
        }

        private static Vector2 Place(int cell) => new Vector2((cell % Side + 0.5f) * Cell - Half, (cell / Side + 0.5f) * Cell - Half);
    }
}
