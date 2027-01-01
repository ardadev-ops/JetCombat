using System.Collections.Generic;
using System.Text;
using JetWars.Flight;
using JetWars.Rendering;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Looks for invalid colours (NaN, infinite, negative) in the picture before bloom can spread them:
    /// full afterburner and vapour, every weather, many directions, with MSAA as in the game. Runs
    /// after every scene build and writes the result to the log.
    /// </summary>
    internal static class PictureCheck
    {
        private const int Width = 960, Height = 540, Views = 48, Samples = 4;

        [MenuItem("JetWars/Check For Invalid Pixels")]
        public static void Run()
        {
            Camera source = Camera.main;
            GameObject jet = GameObject.Find("PlayerJet");
            JetVisual visual = jet != null ? jet.GetComponent<JetVisual>() : null;
            SkyWeather weather = Object.FindAnyObjectByType<SkyWeather>();
            if (source == null || visual == null || weather == null)
            {
                Debug.LogError("[JetWars] Open the FlightPrototype scene before checking the picture.");
                return;
            }
            if (Application.isPlaying)
            {
                Debug.LogWarning("[JetWars] Leave Play mode before checking the picture.");
                return;
            }

            // The preview moves flames and lamps; everything goes back to its place afterwards.
            List<(Transform part, Vector3 scale, Quaternion rotation)> before = new List<(Transform, Vector3, Quaternion)>();
            foreach (Transform part in jet.GetComponentsInChildren<Transform>(true)) before.Add((part, part.localScale, part.localRotation));
            int shown = weather.Current;
            JetVapour vapour = jet.GetComponent<JetVapour>();

            GameObject copy = Object.Instantiate(source.gameObject);
            copy.hideFlags = HideFlags.HideAndDontSave;
            // MSAA matters: the values that go wrong only appear at half covered pixels.
            RenderTexture target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = Samples };
            Texture2D image = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            try
            {
                Camera cam = copy.GetComponent<Camera>();
                UniversalAdditionalCameraData data = copy.GetComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.stopNaN = false;
                cam.targetTexture = target;
                cam.fieldOfView = 60f;
                if (vapour != null) vapour.Preview(1f, 1f);

                StringBuilder report = new StringBuilder();
                int total = 0;
                for (int i = 0; i < weather.Count; i++)
                {
                    weather.Show(i);
                    int bad = 0, pictures = 0;
                    string first = null;
                    for (int view = 0; view < Views; view++)
                    {
                        Place(cam.transform, jet.transform, view);
                        visual.PreviewAfterburner(cam.transform.rotation);
                        cam.Render();
                        int found = Count(target, image, out Vector2Int at);
                        if (found == 0) continue;
                        bad += found;
                        pictures++;
                        if (first == null) first = "view " + view + " at pixel " + at;
                    }
                    total += bad;
                    report.Append(weather.WeatherName).Append(": ").Append(bad);
                    if (bad > 0) report.Append(" in ").Append(pictures).Append(" pictures, first ").Append(first);
                    report.Append(i < weather.Count - 1 ? "; " : "");
                }
                string text = "[JetWars] Invalid pixels in " + Views + " pictures per weather: " + total + " (" + report + ")";
                if (total == 0) Debug.Log(text);
                else Debug.LogError(text);
            }
            finally
            {
                if (vapour != null) vapour.Preview(0f, 0f);
                weather.Show(shown);
                foreach ((Transform part, Vector3 scale, Quaternion rotation) in before)
                {
                    part.localScale = scale;
                    part.localRotation = rotation;
                }
                RenderTexture.active = null;
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }

        /// <summary>Evenly spread around the jet, mostly at the distance of the chase camera.</summary>
        private static void Place(Transform eye, Transform jet, int view)
        {
            float height = 1f - 2f * (view + 0.5f) / Views, turn = view * 2.39996f, flat = Mathf.Sqrt(1f - height * height);
            Vector3 dir = new Vector3(Mathf.Cos(turn) * flat, height * 0.95f, Mathf.Sin(turn) * flat);
            Vector3 centre = jet.TransformPoint(new Vector3(0f, 0f, -6f));
            eye.position = centre + dir.normalized * (10f + view % 4 * 4f);
            eye.LookAt(centre);
        }

        private static int Count(RenderTexture target, Texture2D image, out Vector2Int at)
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            NativeArray<float> values = image.GetPixelData<float>(0);
            int count = 0;
            at = default;
            for (int i = 0; i < values.Length; i += 4)
            {
                if (!PixelRules.IsInvalid(values[i], values[i + 1], values[i + 2])) continue;
                if (count++ == 0) at = new Vector2Int(i / 4 % Width, i / 4 / Width);
            }
            return count;
        }
    }
}
