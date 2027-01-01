using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Position lights: steady red on the left, green on the right, white at the tail, plus a
    /// flashing beacon. Uses glowing billboards only, no real light sources.
    /// </summary>
    public sealed class JetNavLights : MonoBehaviour
    {
        [SerializeField] private Transform left;
        [SerializeField] private Transform right;
        [SerializeField] private Transform tail;
        [SerializeField] private Transform beacon;
        [SerializeField] private float beaconPeriod = 1.3f;

        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private Camera _camera;

        private void Awake()
        {
            Paint();
        }

        /// <summary>Gives every lamp its colour; the design screenshots call this outside Play mode.</summary>
        public void Paint()
        {
            Paint(left, new Color(1.6f, 0.06f, 0.04f));
            Paint(right, new Color(0.05f, 1.4f, 0.25f));
            Paint(tail, new Color(0.9f, 0.9f, 1f));
            Paint(beacon, new Color(2.4f, 0.25f, 0.15f));
        }

        private static void Paint(Transform lamp, Color color)
        {
            if (lamp == null) return;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            color.a = 1f;
            block.SetColor(TintColorId, color);
            lamp.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            Quaternion facing = _camera.transform.rotation;
            // Two short flashes per period, like a strobe.
            float phase = Mathf.Repeat(Time.time, beaconPeriod);
            float flash = phase < 0.06f || (phase > 0.16f && phase < 0.22f) ? 1f : 0f;
            Show(left, facing, 0.34f);
            Show(right, facing, 0.34f);
            Show(tail, facing, 0.24f);
            Show(beacon, facing, 0.75f * flash);
        }

        private static void Show(Transform lamp, Quaternion facing, float size)
        {
            if (lamp == null) return;
            lamp.rotation = facing;
            lamp.localScale = Vector3.one * size;
        }
    }
}
