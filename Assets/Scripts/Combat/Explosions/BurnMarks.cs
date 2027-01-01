using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// What a fight leaves on the world: craters and scorched earth on the ground, burnt holes in
    /// buildings. They stay until Play ends; only when all are in use does the oldest one fade.
    /// </summary>
    public sealed class BurnMarks
    {
        private const float StaySeconds = 36000f, CoolSeconds = 40f;
        private static readonly int AmountId = Shader.PropertyToID("_Amount"), HeatId = Shader.PropertyToID("_Heat"), HoleId = Shader.PropertyToID("_Hole");

        private readonly BurnSlots _slots;
        private readonly Renderer[] _marks;
        private readonly bool[] _hole;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _wait;

        public int Visible => _slots.Burning;

        public BurnMarks(Transform parent, Mesh box, Material material, int capacity)
        {
            _slots = new BurnSlots(capacity);
            _marks = new Renderer[capacity];
            _hole = new bool[capacity];
            for (int i = 0; i < capacity; i++)
            {
                GameObject go = new GameObject("BurnMark_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = box;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;
                _marks[i] = renderer;
            }
        }

        public void Add(Vector3 position, Vector3 normal, float size, bool hole)
        {
            if (size <= 0f) return;
            int slot = _slots.Ignite(StaySeconds);
            _hole[slot] = hole;
            Transform mark = _marks[slot].transform;
            // On a wall the mark keeps upright, so its soot runs upwards.
            Quaternion turn = hole && Mathf.Abs(normal.y) < 0.9f
                ? Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, normal).normalized, normal)
                : Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            mark.SetPositionAndRotation(position, turn);
            // Deep enough to reach the ground on a slope.
            mark.localScale = new Vector3(size, Mathf.Max(4f, size * 0.5f), size);
            _marks[slot].enabled = true;
            _wait = 0f;
        }

        public void Step(float dt)
        {
            _slots.Step(dt);
            _wait -= dt;
            if (_wait > 0f) return;
            _wait = 0.1f; // they change slowly
            for (int i = 0; i < _marks.Length; i++)
            {
                if (!_marks[i].enabled) continue;
                float strength = _slots.Strength(i);
                _marks[i].enabled = strength > 0f;
                _block.SetFloat(AmountId, strength);
                _block.SetFloat(HeatId, Mathf.Clamp01(1f - _slots.Age(i) / CoolSeconds));
                _block.SetFloat(HoleId, _hole[i] ? 1f : 0f);
                _marks[i].SetPropertyBlock(_block);
            }
        }
    }
}
