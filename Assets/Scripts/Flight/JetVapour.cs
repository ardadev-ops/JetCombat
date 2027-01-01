using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Shows vapour over the wings in hard turns and a short cone when the jet accelerates through the
    /// speed of sound. Two prepared meshes are switched on and off, nothing is created while flying.
    /// </summary>
    public sealed class JetVapour : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private Renderer wing;
        [SerializeField] private Renderer cone;

        [Header("Wing")]
        [Tooltip("Load at which the first threads appear (g, as shown in the HUD).")]
        [SerializeField] private float startG = 4f;
        [Tooltip("Load at which the whole wing is covered.")]
        [SerializeField] private float fullG = 8f;

        [Header("Cone near the speed of sound")]
        [SerializeField] private float coneFromSpeed = 325f;
        [SerializeField] private float coneToSpeed = 385f;
        [Tooltip("How long the cone takes to dissolve (seconds).")]
        [SerializeField, Min(0.05f)] private float coneFade = 0.7f;

        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private MaterialPropertyBlock _block;
        private float _wingNow, _coneNow;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            Show(wing, 0f);
            Show(cone, 0f);
        }

        private void LateUpdate()
        {
            if (flight == null) return;
            float dt = Time.deltaTime;
            bool flying = flight.enabled;
            float wingTarget = flying ? VapourRules.Wing(flight.GLoad, startG, fullG) : 0f;
            float coneTarget = flying ? VapourRules.Cone(flight.ForwardSpeed, flight.ForwardAcceleration, coneFromSpeed, coneToSpeed) : 0f;
            // Vapour forms and vanishes within a blink.
            _wingNow = Mathf.MoveTowards(_wingNow, wingTarget, dt * 5f);
            _coneNow = Mathf.MoveTowards(_coneNow, coneTarget, dt * (coneTarget > _coneNow ? 5f : 1f / coneFade));
            Show(wing, _wingNow);
            Show(cone, _coneNow);
        }

        /// <summary>Fixed amounts for the design screenshots; in Play the next frame takes over again.</summary>
        public void Preview(float wingStrength, float coneStrength)
        {
            Show(wing, wingStrength);
            Show(cone, coneStrength);
        }

        private void Show(Renderer vapour, float strength)
        {
            if (vapour == null) return;
            bool visible = strength > 0.01f;
            if (vapour.enabled != visible) vapour.enabled = visible;
            if (!visible) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.SetFloat(StrengthId, strength);
            vapour.SetPropertyBlock(_block);
        }
    }
}
