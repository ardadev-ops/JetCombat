using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// The fireballs: real shapes with a billowing surface instead of flat pictures. Each one bursts
    /// to most of its size at once, then swells slowly while it cools from white to soot.
    /// </summary>
    public sealed class FireVolumes
    {
        public const int Count = 48;
        /// <summary>More than this at once, and blasts get by with fewer side fires.</summary>
        public const int Crowded = 26;
        private static readonly int BallId = Shader.PropertyToID("_Ball"), SeedId = Shader.PropertyToID("_Seed"), StateId = Shader.PropertyToID("_State");

        private sealed class Ball
        {
            public Transform Body;
            public MeshRenderer Renderer;
            public Vector3 Position, Velocity, Seed;
            public float Radius, Life, Age, Wait;
            public bool Lit;
        }

        private readonly Ball[] _balls = new Ball[Count];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public int Burning { get; private set; }

        public FireVolumes(Transform parent, Mesh box, Material material, int sortingOrder)
        {
            for (int i = 0; i < Count; i++)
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
                _balls[i] = new Ball { Body = go.transform, Renderer = renderer };
            }
        }

        /// <summary>Lights a fire after a short wait. The one closest to its end makes room if all are in use.</summary>
        public void Light(Vector3 position, Vector3 velocity, float diameter, float life, float wait)
        {
            Ball ball = _balls[0];
            foreach (Ball other in _balls)
            {
                if (!other.Lit)
                {
                    ball = other;
                    break;
                }
                if (other.Age / other.Life > ball.Age / ball.Life) ball = other;
            }
            if (!ball.Lit) Burning++;
            ball.Lit = true;
            ball.Position = position;
            ball.Velocity = velocity;
            ball.Radius = diameter * 0.5f;
            ball.Life = Mathf.Max(0.1f, life);
            ball.Age = 0f;
            ball.Wait = wait;
            ball.Seed = new Vector3(Random.value, Random.value, Random.value);
            ball.Renderer.enabled = false;
        }

        public void Step(float dt)
        {
            if (Burning == 0) return;
            foreach (Ball ball in _balls)
            {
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
                    ball.Renderer.enabled = false;
                    Burning--;
                    continue;
                }
                ball.Position += (ball.Velocity * Mathf.Exp(-1.8f * ball.Age) + Vector3.up * (ball.Radius * 0.16f)) * dt;
                float radius = ball.Radius * FireRules.Growth(ball.Age, ball.Life);
                ball.Body.position = ball.Position;
                ball.Body.localScale = Vector3.one * (radius * 2.12f);
                _block.SetVector(BallId, new Vector4(ball.Position.x, ball.Position.y, ball.Position.z, radius));
                _block.SetVector(SeedId, new Vector4(ball.Seed.x, ball.Seed.y, ball.Seed.z, share));
                _block.SetVector(StateId, new Vector4(ball.Age, FireRules.Heat(share), 0f, 0f));
                ball.Renderer.SetPropertyBlock(_block);
                ball.Renderer.enabled = true;
                ball.Age += dt;
            }
        }
    }
}
