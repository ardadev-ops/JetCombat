using System.IO;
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
            Vector3 p = jet.transform.position;

            // A temporary copy keeps the scene camera (and the scene's dirty state) untouched.
            GameObject copy = Object.Instantiate(source.gameObject);
            copy.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Camera cam = copy.GetComponent<Camera>();
                Render(cam, "1_chase", source.transform.position, source.transform.position + source.transform.forward, 66f);
                Render(cam, "2_jet_rear", p + new Vector3(9f, 5f, -13f), p, 45f);
                Render(cam, "3_jet_front", p + new Vector3(-10f, 3f, 13f), p, 45f);
                Render(cam, "4_low", new Vector3(120f, 60f, -2300f), new Vector3(0f, 120f, -600f), 65f);
                Render(cam, "5_high", new Vector3(-1500f, 1500f, -3500f), new Vector3(200f, 300f, 800f), 65f);

                GameObject target = GameObject.Find("PracticeTarget_00");
                if (target != null)
                {
                    Vector3 t = target.transform.position;
                    Render(cam, "6_target", t + new Vector3(12f, 6f, -24f), t, 45f);
                }
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }

            Debug.Log("[JetWars] Design screenshots saved to " + Path.GetFullPath(OutputFolder));
        }

        private static void Render(Camera cam, string name, Vector3 position, Vector3 lookAt, float fov)
        {
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
            cam.fieldOfView = fov;

            RenderTexture rt = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                image.Apply();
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
