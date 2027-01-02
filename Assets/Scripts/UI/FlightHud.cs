using System.Collections.Generic;
using JetWars.Combat;
using JetWars.Flight;
using JetWars.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.UI
{
    /// <summary>
    /// Immediate-mode combat HUD: speed and altitude tapes beside the reticle, heading tape, a
    /// pitch ladder that lies on the real horizon, radar, hull / throttle / G bars and target
    /// markers. Drawn at a virtual 1080p height so it scales with the window.
    /// &lt;/summary&gt;
    public sealed class FlightHud : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetInputReader input;
        [SerializeField] private JetGun gun;
        [SerializeField] private JetMissiles missiles;
        [SerializeField] private JetBomb bomb;
        [SerializeField] private JetHealth health;
        [Tooltip("Radius covered by the radar (metres).")]
        [SerializeField, Min(200f)] private float radarRange = 3000f;

        private GUIStyle _small;
        private GUIStyle _smallShadow;
        private GUIStyle _help;
        private GUIStyle _helpShadow;
        private readonly GUIContent _helpContent = new GUIContent();
        private GUIStyle _medium;
        private GUIStyle _mediumShadow;
        private GUIStyle _center;
        private GUIStyle _centerShadow;
        private Texture2D _white;
        private Texture2D _vignette;
        private Texture2D _disc;
        private GUIStyle _tick;
        private GUIStyle _tickShadow;
        private GUIStyle _tickRight;
        private GUIStyle _tickRightShadow;
        private GUIStyle _boxValue;
        private GUIStyle _boxValueShadow;
        private GUIStyle _headline;
        private GUIStyle _headlineShadow;
        private readonly HudCanvas _canvas = new HudCanvas();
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

        private void Awake()
        {
            useGUILayout = false; // everything has a fixed place; saves a second run per frame
            if (health == null) health = FindFirstObjectByType<JetHealth>();
        }

        private void OnDestroy()
        {
            _canvas.Dispose();
            if (_white != null) Destroy(_white);
            if (_vignette != null) Destroy(_vignette);
            if (_disc != null) Destroy(_disc);
        }

        private void Update()
        {
            float frame = Time.unscaledDeltaTime;
            if (frame > 0f) _fps = _fps <= 0f ? 1f / frame : Mathf.Lerp(_fps, 1f / frame, 1f - Mathf.Exp(-3f * frame));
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
                // Soft radial mask (transparent middle, opaque rim), tinted for blackout and damage.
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
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                _vignette.SetPixels(pixels);
                _vignette.Apply();
            }

            if (_disc == null)
            {
                // Radar background: dark disc with a bright rim and a half-range ring.
                const int size = 192;
                _disc = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.975f) / 0.02f);
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.5f) / 0.012f) * 0.35f;
                        float line = Mathf.Max(rim, ring);
                        Color c = Color.Lerp(PanelBack, Accent, line);
                        c.a = d > 0.99f ? 0f : Mathf.Max(PanelBack.a, line * 0.9f);
                        pixels[y * size + x] = c;
                    }
                }
                _disc.SetPixels(pixels);
                _disc.Apply();
            }

            if (_small != null) return;

            _tick = MakeStyle(18, FontStyle.Normal, TextAnchor.MiddleLeft, Muted);
            _tickShadow = MakeShadow(_tick);
            _tickRight = MakeStyle(18, FontStyle.Normal, TextAnchor.MiddleRight, Muted);
            _tickRightShadow = MakeShadow(_tickRight);
            _boxValue = MakeStyle(28, FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
            _boxValueShadow = MakeShadow(_boxValue);
            _headline = MakeStyle(46, FontStyle.Bold, TextAnchor.MiddleCenter, Danger);
            _headlineShadow = MakeShadow(_headline);

            _small = MakeStyle(17, FontStyle.Normal, TextAnchor.MiddleLeft, Muted);
            _smallShadow = MakeShadow(_small);
            _help = MakeStyle(16, FontStyle.Normal, TextAnchor.UpperLeft, Muted);
            _help.wordWrap = true;
            _helpShadow = MakeShadow(_help);
            _medium = MakeStyle(24, FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
            _mediumShadow = MakeShadow(_medium);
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
            if (flight == null || Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            _canvas.Begin();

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
            DrawDamage(w, h, cx, cy);
            if (health != null && !health.IsAlive)
            {
                Text(new Rect(cx - 400f, cy - 40f, 800f, 60f), "ABGESCHOSSEN", _headline, _headlineShadow);
                Text(new Rect(cx - 400f, cy + 24f, 800f, 30f), "Neustart ...", _medium, _mediumShadow);
            }
            else
            {
                DrawPitchLadder(cx, cy, scale);
                DrawSpeedTape(cx - 430f, cy);
                DrawAltitudeTape(cx + 430f, cy);
                DrawHeadingTape(cx);
                DrawReticle(cx, cy);
                DrawTargetMarkers(scale, w, h);
                DrawTargetLock(scale);
                DrawMissileSeeker(scale);
                DrawBombSight(scale);
                DrawWarnings(cx, cy);
            }
            _canvas.Flush(); // the panels below cover markers in the world
            DrawStatusPanel(h);
            DrawRadar(w, h);
            DrawHelp(w, h);
            DrawCornerInfo(w);
            _canvas.Flush();

            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        // ------------------------------------------------------------------ HUD parts

        /// <summary>Darkens the screen edges as sustained high G builds blackout.</summary>
        private void DrawBlackout(float w, float h)
        {
            float level = Mathf.Clamp01(flight.GBlackout);
            if (level <= 0.001f) return;

            Color old = GUI.color;
            GUI.color = new Color(0f, 0.01f, 0.02f, level * 0.22f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), _white, ScaleMode.StretchToFill);
            GUI.color = new Color(0f, 0.01f, 0.03f, level * 0.95f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), _vignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>Red rim after a hit plus a bar pointing towards whoever fired.</summary>
        private void DrawDamage(float w, float h, float cx, float cy)
        {
            if (health == null) return;

            float age = Time.time - health.LastHitTime;
            float flash = Mathf.Clamp01(1f - age / 0.6f);
            float low = health.IsAlive ? Mathf.Clamp01((0.35f - health.Health01) / 0.35f) * 0.35f : 0f;
            float level = Mathf.Max(flash * 0.55f, low);
            if (level > 0.01f)
            {
                Color old = GUI.color;
                GUI.color = new Color(0.85f, 0.05f, 0.02f, level);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), _vignette, ScaleMode.StretchToFill);
                GUI.color = old;
            }

            float hint = Mathf.Clamp01(1f - age / 1.6f);
            if (hint <= 0f || !health.IsAlive) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            // 0 degrees = ahead (top of the circle), clockwise.
            Vector3 local = _camera.transform.InverseTransformDirection(health.LastHitSource - flight.transform.position);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Matrix4x4 matrix = GUI.matrix;
            Rotate(angle, new Vector2(cx, cy));
            DrawRect(new Rect(cx - 45f, cy - 190f, 90f, 7f), new Color(Danger.r, Danger.g, Danger.b, hint));
            GUI.matrix = matrix;
        }

        /// <summary>
        /// Horizon and pitch lines projected through the camera, so they lie on the real horizon.
        /// Kept faint and close to the reticle.
        /// </summary>
        private void DrawPitchLadder(float cx, float cy, float scale)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            Vector3 flat = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.02f) return; // looking straight up or down
            Quaternion heading = Quaternion.LookRotation(flat);

            for (int pitch = -80; pitch <= 80; pitch += 10)
            {
                float halfWidth = pitch == 0 ? 7f : 3f;
                Vector2 left, right;
                if (!Project(heading * Quaternion.Euler(-pitch, -halfWidth, 0f) * Vector3.forward, scale, out left)) continue;
                if (!Project(heading * Quaternion.Euler(-pitch, halfWidth, 0f) * Vector3.forward, scale, out right)) continue;

                Vector2 middle = (left + right) * 0.5f;
                float distance = Vector2.Distance(middle, new Vector2(cx, cy));
                float alpha = Mathf.Clamp01((330f - distance) / 120f) * (pitch == 0 ? 0.6f : 0.32f);
                if (alpha <= 0.01f) continue;

                Color color = new Color(0.75f, 1f, 0.95f, alpha);
                // Gap in the middle keeps the reticle clear.
                DrawLine(left, Vector2.Lerp(left, right, 0.36f), pitch == 0 ? 2.5f : 2f, color);
                DrawLine(Vector2.Lerp(left, right, 0.64f), right, pitch == 0 ? 2.5f : 2f, color);
                if (pitch != 0)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, alpha * 2f);
                    _canvas.Text(new Rect(right.x + 6f, right.y - 13f, 60f, 26f), pitch.ToString(), _tick);
                    GUI.color = old;
                }
            }
        }

        private bool Project(Vector3 direction, float scale, out Vector2 point)
        {
            Vector3 screen = _camera.WorldToScreenPoint(_camera.transform.position + direction * 1000f);
            point = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
            return screen.z > 0f;
        }

        private void DrawSpeedTape(float x, float cy)
        {
            Color status = flight.IsStalling ? Danger : (flight.AfterburnerActive ? Warn : Accent);
            DrawTape(x, cy, flight.SpeedKmh, 50f, 100f, 0.5f, true, status);
            DrawCornerSpeedMark(x, cy);
            Text(new Rect(x - 130f, cy - 204f, 130f, 26f), "KM/H", _tickRight, _tickRightShadow);
        }

        private void DrawAltitudeTape(float x, float cy)
        {
            Color status = flight.Altitude < 150f ? Danger : Accent;
            DrawTape(x, cy, flight.Altitude, 20f, 100f, 1f, false, status);
            Text(new Rect(x, cy - 204f, 130f, 26f), "HÖHE M", _tick, _tickShadow);
        }

        /// <summary>Marks the speed at which the jet turns best, so braking before a turn becomes a visible choice.</summary>
        private void DrawCornerSpeedMark(float x, float cy)
        {
            if (flight.Envelope.Physics <= 0f) return;
            float offset = (flight.Envelope.CornerSpeed * 3.6f - flight.SpeedKmh) * 0.5f;
            // Slides to the end of the scale instead of leaving it, so the direction stays readable.
            float y = cy - Mathf.Clamp(offset, -165f, 165f);
            float alpha = Mathf.Abs(offset) < 30f ? 1f : 0.45f;
            DrawRect(new Rect(x + 4f, y - 3f, 16f, 6f), new Color(Accent.r, Accent.g, Accent.b, alpha));
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Text(new Rect(x + 24f, y - 13f, 80f, 26f), "KURVE", _tick, _tickShadow);
            GUI.color = old;
        }

        /// <summary>Vertical scale sliding behind a fixed value box. Labels sit on the outer side.</summary>
        private void DrawTape(float x, float cy, float value, float minorStep, float majorStep, float pixelsPerUnit, bool labelsLeft, Color color)
        {
            const float half = 170f;
            DrawRect(new Rect(x - 1f, cy - half, 2f, half * 2f), new Color(Accent.r, Accent.g, Accent.b, 0.35f));

            int first = Mathf.CeilToInt((value - half / pixelsPerUnit) / minorStep);
            int last = Mathf.FloorToInt((value + half / pixelsPerUnit) / minorStep);
            int majorEvery = Mathf.Max(1, Mathf.RoundToInt(majorStep / minorStep));
            Color old = GUI.color;
            for (int i = Mathf.Max(0, first); i <= last; i++)
            {
                float mark = i * minorStep;
                float y = cy - (mark - value) * pixelsPerUnit;
                float distance = Mathf.Abs(y - cy);
                float alpha = Mathf.Clamp01((half - distance) / 50f);
                bool major = i % majorEvery == 0;
                float length = major ? 16f : 8f;
                DrawRect(new Rect(labelsLeft ? x - length : x, y - 1f, length, 2f), new Color(Accent.r, Accent.g, Accent.b, 0.8f * alpha));

                if (!major || distance < 30f) continue; // the value box covers the centre
                GUI.color = new Color(1f, 1f, 1f, alpha);
                if (labelsLeft) Text(new Rect(x - 104f, y - 13f, 80f, 26f), mark.ToString("0"), _tickRight, _tickRightShadow);
                else Text(new Rect(x + 24f, y - 13f, 80f, 26f), mark.ToString("0"), _tick, _tickShadow);
                GUI.color = old;
            }

            Rect box = new Rect(labelsLeft ? x - 116f : x + 12f, cy - 21f, 104f, 42f);
            DrawRect(box, new Color(PanelBack.r, PanelBack.g, PanelBack.b, 0.8f));
            DrawFrame(box, 2f, color);
            GUI.color = color == Accent ? Color.white : new Color(1f, 0.85f, 0.7f, 1f);
            Text(box, Mathf.RoundToInt(value).ToString(), _boxValue, _boxValueShadow);
            GUI.color = old;
        }

        private static readonly string[] Compass = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };

        private float Heading()
        {
            Vector3 forward = flight.transform.forward;
            return Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
        }

        private void DrawHeadingTape(float cx)
        {
            const float y = 34f;
            const float half = 270f;
            const float pixelsPerDegree = 5f;
            float heading = Heading();

            DrawRect(new Rect(cx - half, y + 34f, half * 2f, 2f), new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            Color old = GUI.color;
            int first = Mathf.CeilToInt((heading - half / pixelsPerDegree) / 5f);
            int last = Mathf.FloorToInt((heading + half / pixelsPerDegree) / 5f);
            for (int i = first; i <= last; i++)
            {
                float x = cx + (i * 5f - heading) * pixelsPerDegree;
                float alpha = Mathf.Clamp01((half - Mathf.Abs(x - cx)) / 70f);
                int degrees = (int)Mathf.Repeat(i * 5, 360);
                bool major = degrees % 15 == 0;
                DrawRect(new Rect(x - 1f, y + (major ? 24f : 29f), 2f, major ? 10f : 5f), new Color(Accent.r, Accent.g, Accent.b, 0.8f * alpha));
                if (!major) continue;

                GUI.color = new Color(1f, 1f, 1f, alpha);
                Rect label = new Rect(x - 40f, y - 4f, 80f, 26f);
                if (degrees % 45 == 0) Text(label, Compass[degrees / 45], _medium, _mediumShadow);
                else _canvas.Text(new Rect(x - 14f, y - 4f, 60f, 26f), degrees.ToString("000"), _tick);
                GUI.color = old;
            }

            Rect box = new Rect(cx - 34f, y + 40f, 68f, 32f);
            DrawRect(box, PanelBack);
            Text(box, Mathf.RoundToInt(heading % 359.5f).ToString("000") + "°", _medium, _mediumShadow);
        }

        /// <summary>Bottom left: hull, throttle and G as bars.</summary>
        private void DrawStatusPanel(float h)
        {
            const float x = HudLayout.Margin;
            const float tall = 216f;
            float y = h - HudLayout.Margin - tall;
            DrawRect(new Rect(x, y, HudLayout.StatusWidth, tall), PanelBack);
            DrawRect(new Rect(x, y, 4f, tall), Accent);

            float hull = health != null ? health.Health01 : 1f;
            Color hullColor = hull > 0.6f ? Accent : (hull > 0.3f ? Warn : Danger);
            bool shielded = health != null && health.IsProtected;
            DrawBar(x + 18f, y + 12f, "RUMPF", hull, hullColor, shielded ? "SCHUTZ" : Mathf.CeilToInt(hull * 100f) + "%");
            DrawBar(x + 18f, y + 54f, "SCHUB", flight.Throttle, flight.AfterburnerActive ? Warn : Accent,
                flight.AfterburnerActive ? "NB" : Mathf.RoundToInt(flight.Throttle * 100f) + "%");
            float g = Mathf.Max(0f, flight.GLoad);
            DrawBar(x + 18f, y + 96f, "G", g / 10f, g <= 5.5f ? Accent : (g <= 7.5f ? Warn : Danger), g.ToString("0.0"));

            if (missiles == null) return;
            Text(new Rect(x + 18f, y + 138f, 96f, 30f), "RAKETEN", _small, _smallShadow);
            int ready = 0;
            for (int i = 0; i < missiles.RailCount; i++)
            {
                float reload = missiles.Reload01(i);
                if (reload >= 1f) ready++;
                const float width = 21f, pitch = 26f;
                DrawRect(new Rect(x + 112f + i * pitch, y + 148f, width, 10f), new Color(0f, 0f, 0f, 0.5f));
                DrawRect(new Rect(x + 112f + i * pitch, y + 148f, width * reload, 10f), reload >= 1f ? Accent : Warn);
            }
            Text(new Rect(x + 280f, y + 138f, 44f, 30f), ready.ToString(), _small, _smallShadow);

            if (bomb == null) return;
            Text(new Rect(x + 18f, y + 172f, 96f, 30f), "A-BOMBE", _small, _smallShadow);
            DrawRect(new Rect(x + 112f, y + 182f, 151f, 10f), new Color(0f, 0f, 0f, 0.5f));
            DrawRect(new Rect(x + 112f, y + 182f, 151f * bomb.Reload01, 10f), bomb.IsReady ? Danger : Warn);
            Text(new Rect(x + 280f, y + 172f, 44f, 30f), bomb.IsReady ? "B" : "", _small, _smallShadow);
        }

        /// <summary>Ring where the bomb would hit if it were dropped now, red with a countdown while it falls.</summary>
        private void DrawBombSight(float scale)
        {
            if (bomb == null || !bomb.HasImpact) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            bool falling = bomb.IsFalling;
            Vector3 screen = _camera.WorldToScreenPoint(bomb.Impact);
            if (screen.z <= 0f) return;
            Vector2 center = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
            Color color = falling ? Danger : new Color(Warn.r, Warn.g, Warn.b, 0.75f);
            const int corners = 16;
            const float radius = 20f;
            for (int i = 0; i < corners; i += falling ? 1 : 2)
            {
                float a = i * Mathf.PI * 2f / corners, b = (i + 1) * Mathf.PI * 2f / corners;
                DrawLine(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, falling ? 3f : 2f, color);
            }
            DrawRect(new Rect(center.x - 2f, center.y - 2f, 4f, 4f), color);
            if (falling) Text(new Rect(center.x - 150f, center.y + 24f, 300f, 28f), "EINSCHLAG " + Mathf.CeilToInt(bomb.SecondsToImpact), _center, _centerShadow);
        }

        /// <summary>Diamond that closes in on the drone while the missile seeker locks, red when ready to fire.</summary>
        private void DrawMissileSeeker(float scale)
        {
            if (missiles == null || missiles.Target == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            Vector3 screen = _camera.WorldToScreenPoint(missiles.Target.transform.position);
            if (screen.z <= 0f) return;

            Vector2 center = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
            bool locked = missiles.IsLocked;
            float r = Mathf.Lerp(95f, 46f, missiles.Lock01);
            Color color = locked ? Danger : new Color(Accent.r, Accent.g, Accent.b, 0.8f);
            float thickness = locked ? 3f : 2f;
            Vector2 up = center + new Vector2(0f, -r), right = center + new Vector2(r, 0f), down = center + new Vector2(0f, r), left = center + new Vector2(-r, 0f);
            DrawLine(up, right, thickness, color);
            DrawLine(right, down, thickness, color);
            DrawLine(down, left, thickness, color);
            DrawLine(left, up, thickness, color);
            if (locked) Text(new Rect(center.x - 150f, center.y - r - 34f, 300f, 28f), "RAKETE: LEERTASTE", _center, _centerShadow);
        }

        private void DrawBar(float x, float y, string label, float value, Color color, string text)
        {
            Text(new Rect(x, y, 80f, 30f), label, _small, _smallShadow);
            DrawRect(new Rect(x + 74f, y + 10f, 150f, 10f), new Color(0f, 0f, 0f, 0.5f));
            DrawRect(new Rect(x + 74f, y + 10f, 150f * Mathf.Clamp01(value), 10f), color);
            Text(new Rect(x + 232f, y, 80f, 30f), text, _small, _smallShadow);
        }

        /// <summary>Bottom right: drones around the jet, flight direction is up.</summary>
        private void DrawRadar(float w, float h)
        {
            const float radius = HudLayout.RadarRadius;
            float cx = w - HudLayout.Margin - radius;
            float cy = h - HudLayout.Margin - radius;
            GUI.DrawTexture(new Rect(cx - radius, cy - radius, radius * 2f, radius * 2f), _disc, ScaleMode.StretchToFill);
            DrawRect(new Rect(cx - 2f, cy - 8f, 4f, 14f), Accent);
            DrawRect(new Rect(cx - 7f, cy - 1f, 14f, 3f), Accent);

            Quaternion toLocal = Quaternion.Euler(0f, -Heading(), 0f);
            Vector3 own = flight.transform.position;
            IReadOnlyList<PracticeTarget> targets = PracticeTarget.All;
            for (int i = 0; i < targets.Count; i++)
            {
                PracticeTarget target = targets[i];
                if (target == null || !target.IsAlive) continue;
                Vector3 local = toLocal * (target.transform.position - own);
                Vector2 blip = new Vector2(local.x, -local.z) / radarRange;
                bool outside = blip.magnitude > 0.92f;
                if (outside) blip = blip.normalized * 0.92f;
                blip *= radius;

                // Attackers are larger as well as redder, so colour is not the only cue.
                bool attacking = IsAttacking(target);
                float size = attacking ? 10f : (outside ? 4f : 6f);
                Color color = attacking ? Danger : new Color(Warn.r, Warn.g, Warn.b, outside ? 0.5f : 1f);
                DrawRect(new Rect(cx + blip.x - size * 0.5f, cy + blip.y - size * 0.5f, size, size), color);
            }
        }

        private static bool IsAttacking(PracticeTarget target)
        {
            return target.Brain != null && target.Brain.CurrentMode == DroneBrain.Mode.Attack;
        }

        /// <summary>
        /// Rotates in virtual 1080p coordinates. GUIUtility.RotateAroundPivot takes its pivot in
        /// screen pixels and is therefore off at every other window height.
        /// </summary>
        private static void Rotate(float angle, Vector2 pivot)
        {
            GUI.matrix = GUI.matrix
                * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, angle), Vector3.one)
                * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        }

        private void DrawLine(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 delta = b - a;
            Matrix4x4 old = GUI.matrix;
            Rotate(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            DrawRect(new Rect(a.x, a.y - thickness * 0.5f, delta.magnitude, thickness), color);
            GUI.matrix = old;
        }

        private void DrawFrame(Rect r, float thickness, Color color)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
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
                DrawRect(new Rect(cx - 62f, cy - 1f, 36f, 2f), line);
                DrawRect(new Rect(cx + 26f, cy - 1f, 36f, 2f), line);
                DrawRect(new Rect(cx - 1f, cy + 26f, 2f, 16f), line);
            }

            DrawGunHeat(cx, cy + 52f);

            if (flight.IsBarrelRolling)
            {
                Text(new Rect(cx - 150f, cy + 84f, 300f, 26f), "ROLLE", _center, _centerShadow);
            }
            else if (aiming)
            {
                Text(new Rect(cx - 150f, cy + 84f, 300f, 26f), "ZIELEN", _medium, _mediumShadow);
            }

            DrawHitMarker(cx, cy);
        }

        /// <summary>Thin bar below the reticle; only visible while the gun is warm.</summary>
        private void DrawGunHeat(float cx, float y)
        {
            if (gun == null || gun.Heat01 < 0.04f) return;
            float heat = Mathf.Clamp01(gun.Heat01);
            Color color = heat < 0.7f ? Color.Lerp(Accent, Warn, heat / 0.7f) : Color.Lerp(Warn, Danger, (heat - 0.7f) / 0.3f);
            DrawRect(new Rect(cx - 60f, y, 120f, 5f), new Color(0f, 0f, 0f, 0.5f));
            DrawRect(new Rect(cx - 60f, y, 120f * heat, 5f), color);
            if (gun.IsOverheated)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.PingPong(Time.unscaledTime * 3f, 1f) > 0.35f ? 1f : 0.35f);
                Text(new Rect(cx - 120f, y + 6f, 240f, 26f), "ÜBERHITZT", _center, _centerShadow);
                GUI.color = old;
            }
        }

        private void DrawHitMarker(float cx, float cy)
        {
            if (gun == null) return;

            float sinceKill = Time.time - gun.LastKillTime;
            if (sinceKill >= 0f && sinceKill < 1.2f)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1.2f - sinceKill) / 0.4f));
                Text(new Rect(cx - 200f, cy - 112f, 400f, 34f), "ABSCHUSS!", _center, _centerShadow);
                GUI.color = previous;
            }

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
                Rotate(i == 0 ? 45f : -45f, new Vector2(cx, cy));
                DrawRect(new Rect(cx - gap - length, cy - thickness * 0.5f, length, thickness), color);
                DrawRect(new Rect(cx + gap, cy - thickness * 0.5f, length, thickness), color);
            }
            GUI.matrix = old;
        }

        /// <summary>Small box and distance for every drone in range, so distant targets are easy to find.</summary>
        private void DrawTargetMarkers(float scale, float w, float h)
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
                bool attacking = IsAttacking(target);
                Vector3 screen = _camera.WorldToScreenPoint(target.transform.position);
                float gx = screen.x / scale;
                float gy = (Screen.height - screen.y) / scale;
                if (screen.z <= 0f || gx < 0f || gx > w || gy < 0f || gy > h)
                {
                    if (attacking) DrawOffscreenArrow(target.transform.position, w, h);
                    continue;
                }

                Color c = attacking
                    ? new Color(Danger.r, Danger.g, Danger.b, 1f)
                    : new Color(1f, 0.55f, 0.30f, Mathf.Lerp(0.9f, 0.4f, distance / MarkerRange));
                float r = attacking ? 17f : 13f;
                DrawRect(new Rect(gx - r, gy - r, r * 2f, 2f), c);
                DrawRect(new Rect(gx - r, gy + r - 2f, r * 2f, 2f), c);
                DrawRect(new Rect(gx - r, gy - r, 2f, r * 2f), c);
                DrawRect(new Rect(gx + r - 2f, gy - r, 2f, r * 2f), c);
                Text(new Rect(gx + r + 6f, gy - 13f, 90f, 26f), (distance / 1000f).ToString("0.0") + " km", _small, _smallShadow);
            }
        }

        /// <summary>Chevron on a circle around the view centre pointing at an attacker outside the screen.</summary>
        private void DrawOffscreenArrow(Vector3 position, float w, float h)
        {
            Vector3 local = _camera.transform.InverseTransformPoint(position);
            Vector2 direction = new Vector2(local.x, -local.y);
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.up; // exactly behind: point down
            direction.Normalize();

            Vector2 tip = new Vector2(w * 0.5f, h * 0.5f) + direction * 400f;
            Vector2 side = new Vector2(-direction.y, direction.x);
            Color color = new Color(Danger.r, Danger.g, Danger.b, 0.6f + 0.4f * Mathf.PingPong(Time.unscaledTime * 3f, 1f));
            DrawLine(tip, tip - direction * 22f + side * 18f, 5f, color);
            DrawLine(tip, tip - direction * 22f - side * 18f, 5f, color);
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
                Text(new Rect(cx - 200f, cy + 114f, 400f, 30f), "NACHBRENNER", _medium, _mediumShadow);
            }
            else if (flight.AirbrakeActive)
            {
                Text(new Rect(cx - 200f, cy + 114f, 400f, 30f), "LUFTBREMSE", _center, _centerShadow);
            }

            float blink = Mathf.PingPong(Time.unscaledTime * 2.5f, 1f) > 0.35f ? 1f : 0.25f;

            if (flight.GBlackout > 0.08f)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 178f, 400f, 30f), "G-BLACKOUT - ZUG NACHLASSEN", _center, _centerShadow);
                GUI.color = Color.white;
            }

            if ((flight.Altitude < 45f || (health != null && health.TerrainAhead)) && !flight.IsStalling)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 146f, 400f, 30f), "HOCHZIEHEN", _center, _centerShadow);
                GUI.color = Color.white;
            }

            if (!flight.IsStalling && flight.StallWarning > 0.05f)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 178f, 400f, 30f), "ZU LANGSAM", _center, _centerShadow);
                GUI.color = Color.white;
            }

            if (flight.IsStalling)
            {
                GUI.color = new Color(1f, 1f, 1f, blink);
                Text(new Rect(cx - 200f, cy + 146f, 400f, 30f), "STRÖMUNGSABRISS - S UND BREMSE LOSLASSEN", _center, _centerShadow);
                GUI.color = Color.white;
            }
        }

        private void DrawHelp(float w, float h)
        {
            if (!_showHelp)
            {
                Text(new Rect(36f, h - 32f, 130f, 24f), "F1  HILFE", _small, _smallShadow);
                return;
            }

            const string line1 = "W/S Nase runter / hoch  ·  A/D halten = kurven  ·  C = Manuell/Assist  ·  Shift AB  ·  X Luftbremse  ·  R Reset  ·  F3 Wetter  ·  F4 Wolken  ·  F5 Unschärfe  ·  F6 Spiegelung  ·  F7 Auflösung  ·  F1 Hilfe";
            const string line2 = "Q/E = Rolle links / rechts  ·  Gegenrichtung oder erneut drücken = Rolle abbrechen  ·  LMB Feuer  ·  Leertaste Rakete  ·  B Atombombe  ·  RMB Zielen  ·  I Pitch umkehren";
            const string line3 = "Gamepad: LS Nicken/Banken  ·  D-Pad ←/→ Rolle & Abbruch  ·  LT Zielen, RT Feuer, A Rakete, Y Atombombe  ·  RB AB, B Bremse, LB Modus  ·  Start Reset";

            const string all = line1 + "\n" + line2 + "\n" + line3;

            const float inset = 22f;
            float textWidth = HudLayout.HelpWidth(w) - inset * 2f;
            _helpContent.text = all;
            float textHeight = _help.CalcHeight(_helpContent, textWidth);
            Rect panel = HudLayout.Help(w, h, textHeight);
            DrawRect(panel, PanelBack);
            DrawRect(new Rect(panel.x, panel.y, panel.width, 3f), new Color(0.55f, 0.95f, 0.88f, 0.45f));
            Text(new Rect(panel.x + inset, panel.y + 13f, textWidth, textHeight), all, _help, _helpShadow);
        }

        private float _fps;

        /// <summary>Smoothed frame rate and the resolution it was reached with.</summary>
        private void DrawFps(float w)
        {
            string text = "FPS " + Mathf.RoundToInt(_fps) + "  ·  " + ResolutionOption.ShownPercent + " %";
            Text(new Rect(w - 330f, 2f, 294f, 30f), text, _medium, _mediumShadow);
        }

        private void DrawCornerInfo(float w)
        {
            DrawFps(w);
            float y = 32f;
            if (flight != null && flight.ManualRollControl)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "ROLLE MANUELL", _center, _centerShadow);
                y += 34f;
            }
            if (input != null && input.InvertPitch)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "NICKEN UMGEKEHRT", _medium, _mediumShadow);
                y += 34f;
            }
            if (gun != null)
            {
                Text(new Rect(w - 330f, y, 294f, 30f), "ABSCHÜSSE " + gun.Kills.ToString("00"), _medium, _mediumShadow);
            }
        }

        // ------------------------------------------------------------------ helpers

        private void DrawRect(Rect rect, Color color)
        {
            _canvas.Shape(rect, color, _white);
        }

        private void Text(Rect rect, string text, GUIStyle style, GUIStyle shadow)
        {
            _canvas.Text(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, shadow);
            _canvas.Text(rect, text, style);
        }
    }
}
