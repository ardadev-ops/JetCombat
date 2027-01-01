using JetWars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.UI
{
    /// <summary>Camera and keys of the explosion test scene.</summary>
    public sealed class BlastTestControls : MonoBehaviour
    {
        [SerializeField] private SimulatedBlast blast;
        [Tooltip("Where it can go off: field, house, forest.")]
        [SerializeField] private Transform[] places;
        [SerializeField] private float[] earth;
        [SerializeField] private float flySpeed = 220f;
        [Tooltip("What was missing when the scene was built.")]
        [SerializeField, TextArea] private string problems;

        private int _place;
        private float _turn = 200f, _tilt = 6f, _distance = 190f, _fly = -1f, _wait = 1f, _frame = 0.016f;
        private bool _slow, _auto = true;
        private GUIStyle _style;

        private void Update()
        {
            _frame = Mathf.Lerp(_frame, Time.unscaledDeltaTime, 0.05f);
            Keyboard keys = Keyboard.current;
            if (keys != null) Read(keys);
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed || mouse.leftButton.isPressed)
                {
                    Vector2 move = mouse.delta.ReadValue();
                    _turn += move.x * 0.2f;
                    _tilt = Mathf.Clamp(_tilt - move.y * 0.15f, 1f, 85f);
                }
                _distance = Mathf.Clamp(_distance * (1f - mouse.scroll.ReadValue().y * 0.1f), 30f, 3000f);
            }
            if (_auto)
            {
                _wait -= Time.deltaTime;
                if (_wait <= 0f) Fire();
            }
        }

        private void Read(Keyboard keys)
        {
            if (keys.spaceKey.wasPressedThisFrame) Fire();
            if (keys.digit1Key.wasPressedThisFrame) Choose(0);
            if (keys.digit2Key.wasPressedThisFrame) Choose(1);
            if (keys.digit3Key.wasPressedThisFrame) Choose(2);
            if (keys.digit4Key.wasPressedThisFrame) Choose(places.Length);
            if (keys.aKey.wasPressedThisFrame) _auto = !_auto;
            if (keys.fKey.wasPressedThisFrame)
            {
                _fly = 0f;
                Fire();
            }
            if (keys.tKey.wasPressedThisFrame)
            {
                _slow = !_slow;
                Time.timeScale = _slow ? 0.25f : 1f;
            }
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
        }

        private void Choose(int place)
        {
            _place = Mathf.Min(place, places.Length); // one more than there are places: in the air
            Fire();
        }

        private void Fire()
        {
            _wait = 25f;
            blast.Clear();
            if (_place == places.Length) blast.ExplodeInAir(Middle(), new Vector3(60f, 0f, 0f));
            else blast.Explode(places[_place].position, earth[_place]);
        }

        private Vector3 Middle()
        {
            return _place == places.Length ? places[0].position + Vector3.up * 220f : places[_place].position + Vector3.up * 26f;
        }

        private void LateUpdate()
        {
            Vector3 target = Middle();
            if (_fly >= 0f)
            {
                // Past the blast as from a jet: 900 m before it to 900 m behind it.
                _fly += Time.deltaTime;
                float along = _fly * flySpeed - 900f;
                transform.position = target + new Vector3(along, 95f, -130f);
                transform.rotation = Quaternion.LookRotation(Vector3.Lerp(Vector3.right, (target - transform.position).normalized, 0.75f));
                if (along > 900f) _fly = -1f;
                return;
            }
            Quaternion look = Quaternion.Euler(_tilt, _turn, 0f);
            Vector3 eye = target - look * Vector3.forward * _distance;
            eye.y = Mathf.Max(eye.y, 1.7f);
            transform.position = eye;
            transform.rotation = Quaternion.LookRotation(target - eye);
        }

        private void OnGUI()
        {
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            GUI.Label(new Rect(16f, 12f, 1100f, 60f),
                "LEERTASTE Explosion   1 Feld   2 Haus   3 Wald   4 Luft   F Vorbeiflug   T Zeitlupe   A Automatik   Maus ziehen: drehen   Mausrad: Abstand\n"
                + Mathf.RoundToInt(1f / Mathf.Max(0.0001f, _frame)) + " FPS   Karten: " + blast.CardsPlaying, _style);
            if (!string.IsNullOrEmpty(problems)) GUI.Label(new Rect(16f, 60f, 1500f, 800f), "FEHLER:\n" + problems, _style);
        }
    }
}
