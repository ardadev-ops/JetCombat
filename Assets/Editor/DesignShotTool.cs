using System.IO;
using JetWars.Flight;
using JetWars.Rendering;
using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Renders the prototype scene from fixed viewpoints so design changes can be compared
    /// before/after. Output goes to Logs/DesignShots (not tracked by git). The HUD is not included.
    /// </summary>
    public static class DesignShotTool
    {
        private const string OutputFolder = "Logs/DesignShots";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Samples = 4;

        [MenuItem("JetWars/Capture Design Screenshots")]
        public static void Capture()
        {
            Camera source = Camera.main;
            GameObject jet = GameObject.Find("PlayerJet");
            if (source == null || jet == null)
            {
                Debug.LogError("[JetWars] Open the FlightPrototype scene before capturing screenshots.");
                return;
            }

            Directory.CreateDirectory(OutputFolder);
            ShotFiles.Archive(OutputFolder);
            Vector3 p = jet.transform.position;

            // Building the scene replaces the cloud textures; hand the new ones to the shaders.
            SkyWeather weather = Object.FindAnyObjectByType<SkyWeather>();
            if (weather != null) weather.Show(weather.Current);
            JetNavLights lights = jet.GetComponent<JetNavLights>();
            if (lights != null) lights.Paint();

            // A temporary copy keeps the scene camera (and the scene's dirty state) untouched.
            GameObject copy = Object.Instantiate(source.gameObject);
            copy.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = copy.GetComponent<Camera>();
            // The first picture creates the pipeline; before that the upscaler cannot be switched.
            Render(cam, "1_chase", source.transform.position, source.transform.position + source.transform.forward, 66f);
            // STP needs many frames in a row, which a single picture does not have. Without them its low
            // resolution and sharper textures turn rows of windows into zigzag patterns. Full resolution
            // with MSAA comes closest to the finished picture in the game.
            PipelineSwitches switches = new PipelineSwitches();
            bool temporal = PipelineSwitches.TemporalUpscaling;
            try
            {
                PipelineSwitches.TemporalUpscaling = false;
                switches.RenderScale = 1f;
                switches.Msaa = Samples;
                ShotFiles.Begin(OutputFolder); // without the trial picture above
                Render(cam, "1_chase", source.transform.position, source.transform.position + source.transform.forward, 66f);
                Render(cam, "2_jet_rear", p + new Vector3(9f, 5f, -13f), p, 45f);
                Render(cam, "3_jet_front", p + new Vector3(-10f, 3f, 13f), p, 45f);
                Render(cam, "4_low", new Vector3(120f, 60f, -2300f), new Vector3(0f, 120f, -600f), 65f);
                Render(cam, "5_high", new Vector3(-1500f, 1500f, -3500f), new Vector3(200f, 300f, 800f), 65f);

                Render(cam, "7_airbase", new Vector3(20f, 70f, -2330f), new Vector3(215f, 10f, -1880f), 60f);
                Render(cam, "8_newyork", new Vector3(-420f, 420f, -1750f), new Vector3(-1900f, 130f, -100f), 60f);
                Render(cam, "10_street", new Vector3(-2045f, 24f, -560f), new Vector3(-2038f, 40f, -200f), 65f);
                Render(cam, "11_berlin", new Vector3(850f, 260f, -500f), new Vector3(1750f, 60f, 350f), 60f);
                Render(cam, "12_london", new Vector3(2750f, 240f, 2650f), new Vector3(1700f, 50f, 2950f), 60f);
                Render(cam, "13_country", new Vector3(3000f, 420f, -2000f), new Vector3(1700f, 60f, -1350f), 65f);
                Render(cam, "14_hills", new Vector3(-3900f, 520f, -1700f), new Vector3(-2400f, 60f, -2500f), 65f);
                Render(cam, "9_gate", new Vector3(60f, 260f, -2000f), new Vector3(0f, 230f, -1400f), 60f);

                // 30 m above the harbour: what the water shows of the skyline.
                Render(cam, "28_water_low", new Vector3(-1100f, 29f, -1400f), new Vector3(-1900f, 60f, -200f), 60f);

                Render(cam, "15_clouds", new Vector3(-500f, 2300f, -3300f), new Vector3(600f, 2150f, 1500f), 65f);
                Render(cam, "16_sun", p + new Vector3(-13f, 1f, -9f), p + new Vector3(4f, 2f, 0f), 60f);

                JetVapour vapour = jet.GetComponent<JetVapour>();
                if (vapour != null)
                {
                    vapour.Preview(1f, 0f);
                    Render(cam, "17_vapour", p + new Vector3(7f, 8f, -15f), p, 42f);
                    vapour.Preview(0f, 1f);
                    Render(cam, "18_cone", p + new Vector3(18f, 4f, -7f), p, 45f);
                    vapour.Preview(0f, 0f);
                }

                JetVisual flames = jet.GetComponent<JetVisual>();
                if (flames != null)
                {
                    Transform[] parts = jet.GetComponentsInChildren<Transform>(true);
                    Vector3[] scales = System.Array.ConvertAll(parts, part => part.localScale);
                    Quaternion[] turns = System.Array.ConvertAll(parts, part => part.localRotation);
                    Burner("19_burner_rear", new Vector3(3f, 3f, -19f), 50f);
                    Burner("20_burner_side", new Vector3(13f, 2f, -13f), 50f);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        parts[i].localScale = scales[i];
                        parts[i].localRotation = turns[i];
                    }

                    void Burner(string name, Vector3 offset, float fov)
                    {
                        flames.PreviewAfterburner(Quaternion.LookRotation(-offset));
                        Render(cam, name, p + offset, p + Vector3.back * 4f, fov);
                    }
                }

                // The same view in every other weather, and for each one a low view towards the sun.
                if (weather != null)
                {
                    int before = weather.Current;
                    Beams();
                    for (int i = 1; i < weather.Count; i++)
                    {
                        weather.Show(before + i);
                        Render(cam, "weather_" + weather.WeatherName, source.transform.position, source.transform.position + source.transform.forward, 66f);
                        Beams();
                    }
                    weather.Show(before);

                    void Beams()
                    {
                        Vector3 eye = new Vector3(-300f, 420f, -2600f), toSun = -RenderSettings.sun.transform.forward;
                        toSun.y = 0.06f;
                        Render(cam, "29_beams_" + weather.WeatherName, eye, eye + toSun, 66f);
                    }
                }

                ExplosionShots.Capture((name, position, lookAt, fov) => Render(cam, name, position, lookAt, fov));
                ExplosionSeries.Capture(cam, OutputFolder);

                GameObject target = GameObject.Find("PracticeTarget_00");
                if (target != null)
                {
                    Vector3 t = target.transform.position;
                    Render(cam, "6_target", t + new Vector3(12f, 6f, -24f), t, 45f);
                }
            }
            finally
            {
                // The pipeline is a shared asset; leave it as it was.
                switches.Restore();
                PipelineSwitches.TemporalUpscaling = temporal;
                Object.DestroyImmediate(copy);
            }

            Debug.Log("[JetWars] Design screenshots saved to " + Path.GetFullPath(OutputFolder));
        }

        private static void Render(Camera cam, string name, Vector3 position, Vector3 lookAt, float fov)
        {
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
            cam.fieldOfView = fov;

            RenderTexture rt = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Samples };
            Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                image.Apply();
                ShotFiles.Measure(OutputFolder, name, image);
                File.WriteAllBytes(Path.Combine(OutputFolder, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(image);
            }
        }
    }
}
