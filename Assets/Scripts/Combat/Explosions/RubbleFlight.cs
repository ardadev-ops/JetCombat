using System;
using System.Collections.Generic;
using JetWars.Ports.Jolt;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace JetWars.Combat
{
    /// <summary>
    /// Lumps of earth and concrete that a blast throws up. Each one is a rigid body of its own
    /// (<see cref="DebrisBody"/>): it tumbles, bounces, rolls downhill and stays lying where it comes to
    /// rest. They do not hit each other. Oldest first, they are used again.
    /// </summary>
    public sealed class RubbleFlight
    {
        private const int Most = 128, Kinds = 3, MostSteps = 3;
        private const float StepTime = 1f / 60f, GroundBelow = -1.2f;

        private struct Piece
        {
            public bool Alive;
            public Vector3 On, Up, Asked;
            public float Wait;
        }

        private readonly DebrisBody[] _bodies = new DebrisBody[Most];
        private readonly Piece[] _pieces = new Piece[Most];
        private readonly Mesh[] _meshes = new Mesh[Kinds];
        private readonly Matrix4x4[] _places = new Matrix4x4[Most];
        private readonly Craters _craters;
        private readonly Material _material;
        private int _next;
        private float _time;

        /// <summary>A heavy lump came down: place, size in metres.</summary>
        public event Action<Vector3, float> Landed;

        public int Moving { get; private set; }

        public RubbleFlight(Material rubble, Craters craters)
        {
            _craters = craters;
            for (int i = 0; i < Most; i++) _bodies[i] = new DebrisBody { Friction = 0.75f, Restitution = 0.22f };
            System.Random random = new System.Random(5);
            for (int i = 0; i < Kinds; i++) _meshes[i] = Chunk(random);
            if (rubble != null) _material = new Material(rubble) { name = "RubbleFlight", enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
            craters.Opened += Wake;
        }

        /// <summary>Throws lumps out of an impact. Off a wall they fly away from it.</summary>
        public void Throw(Vector3 position, Vector3 normal, float damageRadius)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(damageRadius * 0.4f), 8, 36);
            for (int i = 0; i < count; i++)
            {
                // Few large ones, many small ones; the small ones fly further.
                float share = Mathf.Pow(Random.value, 2.5f), size = Mathf.Lerp(0.35f, Mathf.Min(2.4f, damageRadius * 0.03f), share);
                Vector3 half = new Vector3(Random.Range(0.6f, 1f), Random.Range(0.4f, 0.8f), Random.Range(0.6f, 1.1f)) * size;
                Vector3 direction = (normal * Random.Range(0.7f, 1.6f) + Random.onUnitSphere).normalized;
                if (Vector3.Dot(direction, normal) < 0.15f) direction += normal * 0.5f;
                float speed = Mathf.Lerp(42f, 20f, share) * Random.Range(0.5f, 1.15f);
                _bodies[_next].Launch(position + normal * (half.magnitude + 0.3f) + direction * size, Random.rotation, half, direction * speed, Random.onUnitSphere * (Random.Range(2f, 14f) / Mathf.Max(0.5f, size)));
                _pieces[_next] = new Piece { Alive = true, Asked = Vector3.positiveInfinity, Up = Vector3.up };
                _next = (_next + 1) % Most;
            }
        }

        public void Step(float dt)
        {
            _time = Mathf.Min(_time + dt, MostSteps * StepTime);
            for (; _time >= StepTime; _time -= StepTime) Advance();
        }

        /// <summary>
        /// Shows the lumps in the next picture. Call it once per frame: every call stays in Unity's
        /// queue until the frame ends, so calling it per step would draw each lump along its whole path.
        /// </summary>
        public void Draw()
        {
            if (_material == null) return;
            RenderParams how = new RenderParams(_material)
            {
                shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 20000f),
            };
            for (int kind = 0; kind < Kinds; kind++)
            {
                int count = 0;
                for (int i = kind; i < Most; i += Kinds) if (_pieces[i].Alive) _places[count++] = Place(i);
                if (count > 0) Graphics.RenderMeshInstanced(how, _meshes[kind], 0, _places, count);
            }
        }

        /// <summary>
        /// All lumps where they are now as one mesh, for tools outside Play mode. There no frame ends
        /// between two pictures, so <see cref="Draw"/> would show the lumps of earlier pictures too.
        /// </summary>
        public Material Freeze(Mesh into)
        {
            into.Clear();
            List<CombineInstance> parts = new List<CombineInstance>();
            for (int i = 0; i < Most; i++) if (_pieces[i].Alive) parts.Add(new CombineInstance { mesh = _meshes[i % Kinds], transform = Place(i) });
            into.CombineMeshes(parts.ToArray(), true, true);
            return _material;
        }

        public void Dispose()
        {
            _craters.Opened -= Wake;
            foreach (Mesh mesh in _meshes) Discard(mesh);
            Discard(_material);
        }

        private void Advance()
        {
            Moving = 0;
            for (int i = 0; i < Most; i++)
            {
                ref Piece piece = ref _pieces[i];
                DebrisBody body = _bodies[i];
                if (!piece.Alive || body.Asleep) continue;
                Moving++;
                if (!Feel(ref piece, body)) continue;
                float impact = body.Step(StepTime, Physics.gravity, piece.On, piece.Up);
                if (impact > 9f && body.HalfSize.x > 0.9f) Landed?.Invoke(body.Position, body.HalfSize.x);
                // It sinks in rivers and is gone below the world.
                if (body.Position.y < GroundBelow - 8f) piece.Alive = false;
            }
        }

        /// <summary>Keeps the plane below a lump up to date. One ray whenever it has moved on a little.</summary>
        private bool Feel(ref Piece piece, DebrisBody body)
        {
            piece.Wait -= StepTime;
            Vector3 moved = body.Position - piece.Asked;
            float reach = body.Velocity.y > 0f ? 9f : 1.5f;
            if (piece.Wait > 0f && moved.x * moved.x + moved.z * moved.z < reach) return true;
            piece.Asked = body.Position;
            piece.Wait = 0.5f;
            Vector3 from = body.Position + Vector3.up * 2f;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 600f, ~0, QueryTriggerInteraction.Ignore))
            {
                // Possibly inside a crater and so below the collider, or over the edge of the world.
                Vector3 place = body.Position, up = Vector3.up;
                piece.Alive = _craters.Settle(ref place, ref up);
                piece.On = place;
                piece.Up = up;
                return piece.Alive;
            }
            piece.On = hit.point;
            piece.Up = hit.normal;
            if (hit.normal.y > 0.5f) _craters.Settle(ref piece.On, ref piece.Up);
            return true;
        }

        private void Wake(Vector3 centre, float radius)
        {
            for (int i = 0; i < Most; i++)
            {
                Vector3 off = _bodies[i].Position - centre;
                if (!_pieces[i].Alive || off.x * off.x + off.z * off.z > radius * radius * 1.2f) continue;
                _bodies[i].Wake();
                _pieces[i].Wait = 0f;
            }
        }

        private Matrix4x4 Place(int i)
        {
            return Matrix4x4.TRS(_bodies[i].Position, _bodies[i].Rotation, _bodies[i].HalfSize);
        }

        /// <summary>A box from -1 to 1 with broken corners. Every face has its own points, so edges stay sharp.</summary>
        private static Mesh Chunk(System.Random random)
        {
            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float Bite() => 1f - 0.45f * (float)random.NextDouble();
                corners[i] = new Vector3((i & 1) == 0 ? -Bite() : Bite(), (i & 2) == 0 ? -Bite() : Bite(), (i & 4) == 0 ? -Bite() : Bite());
            }
            int[] faces = { 0, 2, 3, 1, 5, 7, 6, 4, 4, 6, 2, 0, 1, 3, 7, 5, 2, 6, 7, 3, 4, 0, 1, 5 };
            Vector3[] points = new Vector3[36];
            Vector2[] uv = new Vector2[36];
            int[] triangles = new int[36];
            Vector2[] square = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            for (int face = 0, at = 0; face < 6; face++)
            {
                foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
                {
                    points[at] = corners[faces[face * 4 + corner]];
                    uv[at] = square[corner] * 0.5f + new Vector2(face % 3, face / 3) * 0.3f;
                    triangles[at] = at++;
                }
            }
            Mesh mesh = new Mesh { name = "RubbleChunk", hideFlags = HideFlags.HideAndDontSave, vertices = points, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Discard(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
