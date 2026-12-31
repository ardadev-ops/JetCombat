using UnityEngine;

namespace JetWars.World
{
    /// <summary>Constant rotation around the local z axis (wind turbine rotors).</summary>
    public sealed class Spin : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 55f;

        private void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
