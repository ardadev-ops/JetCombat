using UnityEngine;

namespace JetWars.World
{
    /// <summary>Harmless air traffic: flies a circle and looks where it is going.</summary>
    public sealed class CirclingFlight : MonoBehaviour
    {
        [SerializeField] private Vector3 center;
        [SerializeField] private float radius = 500f;
        [SerializeField] private float speed = 40f;
        [SerializeField] private float phase;
        [SerializeField] private float bank = 8f;

        private void Update()
        {
            float angle = phase + Time.time * speed / Mathf.Max(1f, radius);
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 position = center + outward * radius + Vector3.up * (Mathf.Sin(angle * 3f) * 6f);
            Vector3 forward = new Vector3(-outward.z, 0f, outward.x);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, bank));
        }
    }
}
