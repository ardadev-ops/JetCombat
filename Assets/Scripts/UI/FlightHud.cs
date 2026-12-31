using System.Collections.Generic;
using JetWars.Combat;
using JetWars.Flight;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.UI
{
    /// <summary>
    /// Minimal immediate-mode HUD for the flight prototype: speed, altitude, throttle,
    /// gun status, reticle, bank indicator and a few warning lights. Drawn at a virtual
    /// 1080p height so it scales with the window. Will be replaced by a proper UI canvas later.
    /// &lt;/summary&gt;
    public sealed class FlightHud : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetInputReader input;
        [SerializeField] private JetGun gun;

        private GUIStyle _label;
        private GUIStyle _labelShadow;
        private GUIStyle _value;
        private GUIStyle _valueShadow;
        private GUIStyle _unit;
        private GUIStyle _unitShadow;
        private GUIStyle _small;
        private GUIStyle _smallShadow;
        private GUIStyle _medium;
        private GUIStyle _mediumShadow;
        private GUIStyle _status;
        private GUIStyle _statusShadow;
        private GUIStyle _statusFire;
        private GUIStyle _statusFireShadow;
        private GUIStyle _statusDanger;
        private GUIStyle _statusDangerShadow;
        private GUIStyle _center;
        private GUIStyle _centerShadow;
        private Texture2D _white;
        private Texture2D _vignette;
        private Camera _camera;
        private bool _showHelp = true;
        private float _helpHideAt = -1f;

        private const float HelpAutoHideSeconds = 10f;
        private const float MarkerRange = 3000f;

        private static readonly Color Accent = new Color(0.55f, 0.95f, 0.88f, 1f);
        private static readonly Color Warn = new Color(1f, 0.55f, 0.18f, 1f);
        private static readonly Color Danger = new Color(1f, 0.24f, 0.16f, 1f);
        private static readonly Color Muted = new Color(0.72f, 0.86f, 0.84f, 0.9f);
        private static readonly Color PanelBack = new Color(0.01f, 0.04f, 0.06f, 0.58f);
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.7f);

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame)
            {
                _showHelp = !_showHelp;
                _helpHideAt = float.PositiveInfinity; // opened by hand: stays until F1
            }

            // The controls cover the lower view, so they only stay up at the start.
            if (_helpHideAt < 0f) _helpHideAt = Time.unscaledTime + HelpAutoHideSeconds;
            if (_showHelp && Time.unscaledTime >= _helpHideAt) _showHelp = false;
        }

        private void EnsureStyles()
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }

            if (_vignette == null)
            {
                // Soft radial tunnel-vision mask for G-blackout (transparent middle, dark rim).
                const int size = 128;
                _vignette = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float t = Mathf.Clamp01((d - 0.28f) / 0.68f);
                        float a = t * t * (3f - 2f * t);
                        pixels[y * size + x] = new Color(0f, 0f, 0f, a);
                    }
                }
                _vignette.SetPixels(pixels);
                _vignette.Apply();
            }

            if (_label != null) return;

            _label = MakeStyle(20, FontStyle.Normal, TextAnchor.MiddleLeft, Accent);
            _labelShadow = MakeShadow(_label);
            _value = MakeStyle(42, FontStyle.Bold, TextAnchor.MiddleRight, Accent);
            _valueShadow = MakeShadow(_value);
            _unit = MakeStyle(18, FontStyle.Normal, TextAnchor.MiddleLeft, Muted);
            _unitShadow = MakeShadow(_unit);
            _small = MakeStyle(17, FontStyle.Normal, TextAnchor.MiddleLeft, Muted);
            _smallShadow = MakeShadow(_small);
            _medium = MakeStyle(24, FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
            _mediumShadow = MakeShadow(_medium);
            _status = MakeStyle(22, FontStyle.Bold, TextAnchor.MiddleLeft, Accent);
            _statusShadow = MakeShadow(_status);
            _statusFire = MakeStyle(22, FontStyle.Bold, TextAnchor.MiddleLeft, Warn);
            _statusFireShadow = MakeShadow(_statusFire);
            _statusDanger = MakeStyle(22, FontStyle.Bold, TextAnchor.MiddleLeft, Danger);
            _statusDangerShadow = MakeShadow(_statusDanger);
            _center = MakeStyle(22, FontStyle.Bold, TextAnchor.MiddleCenter, Warn);
            _centerShadow = MakeShadow(_center);
        }

        private static GUIStyle MakeStyle(int fontSize, FontStyle fontStyle, TextAnchor anchor, Color color)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = anchor,
                wordWrap = false,
                richText = false,
                normal = { textColor = color }
            };
        }

        private static GUIStyle MakeShadow(GUIStyle source)
        {
            GUIStyle shadow = new GUIStyle(source);
            shadow.normal.textColor = ShadowColor;
            return shadow;
        }

        private void OnGUI()
        {
            if (flight == null) return;
            EnsureStyles();

            float scale = Mathf.Max(0.5f, Screen.height / 1080f);
            float w = Screen.width / scale;
            const float h = 1080f;
            float cx = w * 0.5f;
            // Keep in sync with JetGun.reticleViewportY (1 - 0.46 = 0.54).
            float cy = h * 0.46f;

            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            DrawBlackout(w, h);
            DrawMainPanel();
            DrawReticle(cx, cy);
            DrawTargetMarkers(scale);
            DrawTargetLock(scale);
            DrawWarnings(cx, cy);
            DrawHelp(w, h);
            DrawCornerInfo(w);

            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        // ------------------------------------------------------------------ HUD parts

        /// <summary>Darkens the screen edges as sustained high G builds blackout.</summary>
        private void DrawBlackout(float w, float h)
        {
            float level = Mathf.Clamp01(flight.GBlackout);
            if (level <= 0.001f) return;

            DrawRect(new Rect(0f, 0f, w, h), new Color(0f, 0.01f, 0.02f, level * 0.22f));
            Color old = GUI.color;
            GUI.color = new Color(0f, 0.01f, 0.03f, level * 0.95f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), _vignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        private void DrawMainPanel()
        {
            DrawRect(new Rect(36f, 32f, 380f, 288f), PanelBack);
            DrawRect(new Rect(36f, 32f, 5f, 288f), Accent);

            // SPD
            Text(new Rect(56f, 44f, 70f, 30f), "SPD", _label, _labelShadow);
            Text(new Rect(120f, 36f, 200f, 46f), Mathf.RoundToInt(flight.SpeedKmh).ToString("0000"), _value, _valueShadow);
            Text(new Rect(328f, 58f, 70f, 24f), "km/h", _unit, _unitShadow);

            // ALT
            Text(new Rect(56f, 94f, 70f, 30f), "ALT", _label, _labelShadow);
            Text(new Rect(120f, 86f, 200f, 46f), Mathf.RoundToInt(flight.Altitude).ToString("0000"), _value, _valueShadow);
            Text(new Rect(328f, 108f, 70f, 24f), "m", _unit, _unitShadow);

            // THR
            Text(new Rect(56f, 146f, 70f, 28f), "THR", _label, _labelShadow);
            Color barColor = flight.AfterburnerActive ? Warn : Accent;
            DrawRect(new Rect(132f, 155f, 200f, 10f), new Color(0f, 0f, 0f, 0.45f));
            DrawRect(new Rect(132f, 155f, 200f * Mathf.Clamp01(flight.Throttle), 10f), barColor);
            DrawRect(new Rect(132f + 200f * 0.5f, 152f, 2f, 16f), new Color(1f, 1f, 1f, 0.35f));
            Text(new Rect(336f, 146f, 72f, 28f), (flight.Throttle * 100f).ToString("0") + "%", _label, _labelShadow);

            // GUN
            bool overheated = gun != null && gun.IsOverheated;
            bool firing = gun != null ? gun.IsFiring : (input != null && input.FireHeld);
            Text(new Rect(56f, 188f, 70f, 28f), "GUN", _label, _labelShadow);
            if (overheated)
            {
                float alpha = Mathf.PingPong(Time.unscaledTime * 3f, 1f) > 0.35f ? 1f : 0.35f;
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                Text(new Rect(126f, 188f, 220f, 28f), "OVERHEAT", _statusDanger, _statusDangerShadow);
                GUI.color = oldColor;
            }
            else if (firing)
            {
                Text(new Rect(126f, 188f, 220f, 28f), "FIRING", _statusFire, _statusFireShadow);
            }
            else
            {
                Text(new Rect(126f, 188f, 220f, 28f), "READY", _status, _statusShadow);
            }

            // HEAT
            float heat = gun != null ? Mathf.Clamp01(gun.Heat01) : 0f;
            Color heatColor = heat < 0.7f
                ? Color.Lerp(Accent, Warn, heat / 0.7f)
                : Color.Lerp(Warn, Danger, (heat - 0.7f) / 0.3f);
            Text(new Rect(56f, 220f, 70f, 26f), "HEAT", _label, _labelShadow);
            DrawRect(new Rect(132f, 229f, 200f, 10f), new Color(0f, 0f, 0f, 0.45f));
            DrawRect(new Rect(132f, 229f, 200f * heat, 10f), heatColor);
            Text(new Rect(336f, 220f, 72f, 26f), Mathf.RoundToInt(heat * 100f) + "%", _label, _labelShadow);

            // G-LOAD
            float g = Mathf.Max(0f, flight.GLoad);
            Color gColor = g <= 5.5f ? Accent : (g <= 7.5f ? Warn : Danger);
            Text(new Rect(56f, 252f, 70f, 28f), "G", _label, _labelShadow);
            DrawRect(new Rect(132f, 261f, 200f, 10f), new Color(0f, 0f, 0f, 0.45f));
            DrawRect(new Rect(132f, 261f, 200f * Mathf.Clamp01(g / 10f), 10f), gColor);
            Text(new Rect(336f, 252f, 72f, 28f), g.ToString("0.0") + " g", _label, _labelShadow);
        }

        private bool HasLock => gun != null && gun.LockedTarget != null && gun.LockedTarget.IsAlive;

        private void DrawReticle(float cx, float cy)
        {
            bool aiming = input != null && input.AimHeld;
            Color line = new Color(0.85f, 1f, 0.97f, 0.8f);
            Color bright = new Color(0.55f, 0.95f, 0.88f, 0.95f);
            Color lockColor = new Color(1f, 0.62f, 0.2f, 1f);

            DrawRect(new Rect(cx - 2f, cy - 2f, 4f, 4f), HasLock ? lockColor : (aiming ? bright : line));

            if (aiming)
            {
                // Tight gunnery reticle.
                const float gap = 16f;
                const float length = 26f;
                DrawRect(new Rect(cx - gap - length, cy - 1f, length, 2f), bright);
                DrawRect(new Rect(cx + gap, cy - 1f, length, 2f), bright);
                DrawRect(new Rect(cx - 1f, cy - gap - length, 2f, length), bright);
                DrawRect(new Rect(cx - 1f, cy + gap, 2f, length), bright);
            }
            else
            {
                DrawRect(new Rect(cx - 130f, cy - 1f, 80f, 2f), line);
                DrawRect(new Rect(cx + 50f, cy - 1f, 80f, 2f), line);
                DrawRect(new Rect(cx - 50f, cy - 11f, 2f, 22f), line);
                DrawRect(new Rect(cx + 48f, cy - 11f, 2f, 22f), line);
            }

            // Bank indicator: rotates with the jet's bank angle (-angle = GUI counter-clockwise).
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(-flight.BankAngle, new Vector2(cx, cy));
            Color bankColor = new Color(0.85f, 1f, 0.97f, aiming ? 0.55f : 0.35f);
            DrawRect(new Rect(cx - 330f, cy - 1.5f, 190f, 3f), bankColor);
            DrawRect(new Rect(cx + 140f, cy - 1.5f, 190f, 3f), bankColor);
            GUI.matrix = old;

            if (flight.IsBarrelRolling)
            {
                Text(new Rect(cx - 150f, cy + 64f, 300f, 26f), "ROLL", _center, _centerShadow);
            }
            else if (aiming)
            {
                Text(new Rect(cx - 150f, cy + 64f, 300f, 26f), "AIM", _medium, _mediumShadow);
            }

            DrawHitMarker(cx, cy);
        }

        private void DrawHitMarker(float cx, float cy)
        {
            if (gun == null) return;

            const float hitDuration = 0.18f;
            const float killDuration = 0.4f;
            float now = Time.time;
            float killAge = now - gun.LastKillTime;
            float hitAge = now - gun.LastHitTime;

            bool kill = killAge >= 0f && killAge < killDuration;
            if (!kill && (hitAge < 0f || hitAge >= hitDuration)) return;

            float t = kill ? killAge / killDuration : hitAge / hitDuration;
            float alpha = 1f - t * t;
            Color color = kill ? new Color(1f, 0.42f, 0.12f, alpha) : new Color(1f, 1f, 1f, alpha);
            float gap = (kill ? 20f : 16f) + t * 10f;
            float length = kill ? 16f : 11f;
            float thickness = kill ? 4f : 3f;

            Matrix4x4 old = GUI.matrix;
            for (int i = 0; i < 2; i++)
            {
                GUI.matrix = old;
                GUIUtility.RotateAroundPivot(i == 0 ? 45f : -45f, new Vector2(cx, cy));
                DrawRect(new Rect(cx - gap - length, cy - thickness * 0.5f, length, thickness), color);
                DrawRect(new Rect(cx + gap, cy - thickness * 0.5f, length, thickness), color);
            }
            GUI.matrix = old;
        }

        /// <summary>Small box and distance for every drone in range, so distant targets are easy to find.</summary>
        private void DrawTargetMarkers(float scale)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            Vector3 eye = _camera.transform.position;
            IReadOnlyList<PracticeTarget> targets = PracticeTarget.All;
            for (int i = 0; i < targets.Count; i++)
            {
                PracticeTarget target = targets[i];
                if (target == null || !target.IsAlive) continue;
                if (HasLock && target == gun.LockedTarget) continue;

                float distance = Vector3.Distance(eye, target.transform.position);
                if (distance > MarkerRange) continue;
                Vector3 screen = _camera.WorldToScreenPoint(target.transform.position);
                if (screen.z <= 0f) continue;

                float gx = screen.x / scale;
                float gy = (Screen.height - screen.y) / scale;
                Color c = new Color(1f, 0.42f, 0.30f, Mathf.Lerp(0.95f, 0.45f, distance / MarkerRange));
                const float r = 13f;
                DrawRect(new Rect(gx - r, gy - r, r * 2f, 2f), c);
                DrawRect(new Rect(gx - r, gy + r - 2f, r * 2f, 2f), c);
                DrawRect(new Rect(gx - r, gy - r, 2f, r * 2f), c);
                DrawRect(new Rect(gx + r - 2f, gy - r, 2f, r * 2f), c);
                Text(new Rect(gx + r + 6f, gy - 13f, 90f, 26f), (distance / 1000f).ToString("0.0") + " km", _small, _smallShadow);
            }
        }

        /// <summary>Orange tracking brackets around the drone the aim assist is locked on.</summary>
        private void DrawTargetLock(float scale)
        {
            if (!HasLock) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            Vector3 screen = _camera.WorldToScreenPoint(gun.LockedTarget.transform.position);
            if (screen.z <= 0f) return;

            float gx = screen.x / scale;
            float gy = (Screen.height - screen.y) / scale;
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 10f);
            float r = 32f * pulse;
            const float len = 12f;
            const float th = 3f;
            Color c = new Color(1f, 0.62f, 0.2f, 0.95f);

            // Four corner brackets.
            DrawRect(new Rect(gx - r, gy - r, len, th), c);
            DrawRect(new Rect(gx - r, gy - r, th, len), c);
            DrawRect(new Rect(gx + r - len, gy - r, len, th), c);
            DrawRect(new Rect(gx + r - th, gy - r, th, len), c);
            DrawRect(new Rect(gx - r, gy + r - th, len, th), c);
            DrawRect(new Rect(gx - r, gy + r - len, th, len), c);
            DrawRect(new Rect(gx + r - len, gy + r - th, len, th), c);
            DrawRect(new Rect(gx + r - th, gy + r - len, th, len), c);

            Text(new Rect(gx - 50f, gy + r + 4f, 100f, 24f), "LOCK", _center, _centerShadow);
        }

        private void DrawWarnings(float cx, float cy)
        {
            if (flight.AfterburnerActive)
            {
                Text(new Rect(cx - 200f, cy + 92f, 400f, 30f), "AFTERBURNER", _medium, _mediumShadow);
            }
            else if (flight.AirbrakeActive)
            {
                Text(new Rect(cx - 200f, cy + 92f, 400f, 30f), "AIRBRAKE", _center, _centerShadow);
            }

            float blink = Mathf.PingPong(Time.unscaledTime * 2.5f, 1f) > 0.35f ? 1f : 0.25f;

            if (flight.GBlackout > 0.08f)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 160f, 400f, 30f), "G-BLACKOUT - EASE OFF THE PULL", _center, _centerShadow);
                GUI.color = Color.white;
            }

            if (flight.Altitude < 45f && !flight.IsStalling)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 126f, 400f, 30f), "PULL UP", _center, _centerShadow);
                GUI.color = Color.white;
            }

            if (flight.IsStalling)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 126f, 400f, 30f), "STALL - DIVE TO GAIN SPEED", _center, _centerShadow);
                GUI.color = Color.white;
            }
        }

        private void DrawHelp(float w, float h)
        {
            if (!_showHelp)
            {
                Text(new Rect(w - 150f, h - 38f, 130f, 24f), "F1  HILFE", _small, _smallShadow);
                return;
            }

            float panelWidth = 1320f;
            float x = (w - panelWidth) * 0.5f;
            DrawRect(new Rect(x, h - 138f, panelWidth, 114f), PanelBack);
            DrawRect(new Rect(x, h - 138f, panelWidth, 3f), new Color(0.55f, 0.95f, 0.88f, 0.45f));

            const string line1 = "W/S Nase runter / hoch  ·  A/D halten = kurven  ·  C = Manuell/Assist  ·  Shift AB  ·  X Luftbremse  ·  R Reset  ·  F1 Hilfe";
            const string line2 = "A/D 2× oder Q/E = Rolle  ·  Gegenrichtung oder erneut drücken = Rolle abbrechen  ·  LMB Feuer  ·  RMB Zielen  ·  I Pitch umkehren";
            const string line3 = "Gamepad: LS Nicken/Banken  ·  D-Pad ←/→ Rolle & Abbruch  ·  LT Zielen, RT Feuer  ·  RB AB, B Bremse, LB Modus  ·  Start Reset";

            Text(new Rect(x + 26f, h - 132f, panelWidth - 52f, 30f), line1, _small, _smallShadow);
            Text(new Rect(x + 26f, h - 100f, panelWidth - 52f, 30f), line2, _small, _smallShadow);
            Text(new Rect(x + 26f, h - 68f, panelWidth - 52f, 30f), line3, _small, _smallShadow);
        }

        private void DrawCornerInfo(float w)
        {
            float y = 36f;
            if (flight != null && flight.ManualRollControl)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "MANUAL ROLL", _center, _centerShadow);
                y += 34f;
            }
            if (input != null && input.InvertPitch)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "PITCH INVERTED", _medium, _mediumShadow);
                y += 34f;
            }
            if (gun != null)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "KILLS " + gun.Kills.ToString("00"), _medium, _mediumShadow);
            }
        }

        // ------------------------------------------------------------------ helpers

        private void DrawRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        private static void Text(Rect rect, string text, GUIStyle style, GUIStyle shadow)
        {
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, shadow);
            GUI.Label(rect, text, style);
        }
    }
}
