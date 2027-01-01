using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// The fireballs: real shapes with a billowing surface instead of flat pictures. All balls of one
    /// explosion form a blaze and are drawn together in one box, so they melt into a single shape. Each ball
    /// bursts to most of its size at once, then swells slowly while it cools from white to soot.
    /// </summary>
    public sealed class FireVolumes
    {
        public const int Blazes = 10;
        /// <summary>Balls per blaze; Fireball.hlsl has arrays of the same length.</summary>
        public const int MostBalls = 12;
        /// <summary>More balls than this at once, and blasts get by with fewer side fires.</summary>
        public const int Crowded = 26;
        // Room around the balls for merging and frayed edges, in radii of the ball and of the largest ball.
        private const float Margin = 1.1f, MergeMargin = 0.14f;
        private static readonly int BlazeId = Shader.PropertyToID("_Blaze"), SeedId = Shader.PropertyToID("_Seed"),
            BallsId = Shader.PropertyToID("_FireBalls"), StatesId = Shader.PropertyToID("_FireStates"), CountId = Shader.PropertyToID("_FireCount");

        private struct Ball
        {
            public Vector3 Position, Velocity;
            public float Radius, Life, Age, Wait;
            public bool Lit;
        }

        private sealed class Blaze
        {
            public readonly Ball[] Balls = new Ball[MostBalls];
            public Transform Body;
            public MeshRenderer Renderer;
            public Vector3 Seed;
            public float Scale, Age;
            public int Used, Lit;
        }

        private readonly Blaze[] _blazes = new Blaze[Blazes];
        private readonly Vector4[] _balls = new Vector4[MostBalls], _states = new Vector4[MostBalls];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        /// <summary>Balls alight, those still waiting included.</summary>
        public int Burning { get; private set; }

        public FireVolumes(Transform parent, Mesh box, Material material, int sortingOrder)
        {
            for (int i = 0; i < Blazes; i++)
            {
                GameObject go = new GameObject("Fireball_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = box;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = sortingOrder;
                renderer.enabled = false;
                _blazes[i] = new Blaze { Body = go.transform, Renderer = renderer };
            }
        }

        /// <summary>Makes room for the fires of one explosion and returns their number. The oldest blaze goes if all are in use.</summary>
        public int Begin(float diameter)
        {
            int pick = 0;
            for (int i = 0; i < Blazes; i++)
            {
                if (_blazes[i].Lit == 0)
                {
                    pick = i;
                    break;
                }
                if (_blazes[i].Age > _blazes[pick].Age) pick = i;
            }
            Blaze blaze = _blazes[pick];
            Burning -= blaze.Lit;
            blaze.Used = blaze.Lit = 0;
            blaze.Age = 0f;
            blaze.Scale = Mathf.Max(0.5f, diameter * 0.5f);
            blaze.Seed = new Vector3(Random.value, Random.value, Random.value);
            blaze.Renderer.enabled = false;
            return pick;
        }

        /// <summary>Lights one ball of a blaze after a short wait.</summary>
        public void Light(int number, Vector3 position, Vector3 velocity, float diameter, float life, float wait)
        {
            Blaze blaze = _blazes[number];
            if (blaze.Used == MostBalls) return;
            blaze.Balls[blaze.Used++] = new Ball { Lit = true, Position = position, Velocity = velocity, Radius = diameter * 0.5f, Life = Mathf.Max(0.1f, life), Wait = wait };
            blaze.Lit++;
            Burning++;
        }

        public void Step(float dt)
        {
            if (Burning == 0) return;
            foreach (Blaze blaze in _blazes) if (blaze.Lit > 0) Step(blaze, dt);
        }

        private void Step(Blaze blaze, float dt)
        {
            int shown = 0;
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (int i = 0; i < blaze.Used; i++)
            {
                ref Ball ball = ref blaze.Balls[i];
                if (!ball.Lit) continue;
                if (ball.Wait > 0f)
                {
                    ball.Wait -= dt;
                    continue;
                }
                float share = ball.Age / ball.Life;
                if (share >= 1f)
                {
                    ball.Lit = false;
                    blaze.Lit--;
                    Burning--;
                    continue;
                }
                ball.Position += (ball.Velocity * Mathf.Exp(-1.8f * ball.Age) + Vector3.up * (ball.Radius * 0.16f)) * dt;
                float radius = ball.Radius * FireRules.Growth(ball.Age, ball.Life);
                _balls[shown] = new Vector4(ball.Position.x, ball.Position.y, ball.Position.z, radius);
                _states[shown++] = new Vector4(share, FireRules.Heat(ball.Age, ball.Life), 0f, 0f);
                Vector3 reach = Vector3.one * (radius * Margin + blaze.Scale * MergeMargin);
                low = Vector3.Min(low, ball.Position - reach);
                high = Vector3.Max(high, ball.Position + reach);
                ball.Age += dt;
            }
            blaze.Age += dt;
            blaze.Renderer.enabled = shown > 0;
            if (shown == 0) return;

            Vector3 centre = (low + high) * 0.5f;
            for (int i = 0; i < shown; i++)
            {
                Vector4 ball = _balls[i];
                _balls[i] = new Vector4(ball.x - centre.x, ball.y - centre.y, ball.z - centre.z, ball.w) / blaze.Scale;
            }
            blaze.Body.position = centre;
            blaze.Body.localScale = high - low;
            _block.SetVector(BlazeId, new Vector4(centre.x, centre.y, centre.z, blaze.Scale));
            // The pattern travels with the first ball, so it does not swim when the box changes.
            Vector3 seed = blaze.Seed * 7f + (centre - blaze.Balls[0].Position) / blaze.Scale;
            _block.SetVector(SeedId, new Vector4(seed.x, seed.y, seed.z, blaze.Age));
            _block.SetVectorArray(BallsId, _balls);
            _block.SetVectorArray(StatesId, _states);
            _block.SetFloat(CountId, shown);
            blaze.Renderer.SetPropertyBlock(_block);
        }
    }
}
