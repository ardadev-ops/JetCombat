using System;
using System.IO;
using JetWars.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JetWars.EditorTools
{
    /// <summary>
    /// One sheet per kind of explosion: 300, 800 and 2000 m away (rows) after 0.05, 0.3, 1, 3 and
    /// 10 seconds (columns). Shows at a glance whether size, colour and course are right.
    /// </summary>
    internal static class ExplosionSeries
    {
        private const int Width = 640, Height = 360;
        private static readonly float[] Distances = { 300f, 800f, 2000f }, Moments = { 0.05f, 0.3f, 1f, 3f, 10f };

        [MenuItem("JetWars/Capture Explosion Series")]
        private static void CaptureFromMenu()
        {
            if (Camera.main == null)
            {
                Debug.LogError("[JetWars] Open the FlightPrototype scene before capturing explosions.");
                return;
            }
            const string folder = "Logs/DesignShots";
            Directory.CreateDirectory(folder);
            GameObject copy = Object.Instantiate(Camera.main.gameObject);
            copy.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Capture(copy.GetComponent<Camera>(), folder);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
            Debug.Log("[JetWars] Explosion series saved to " + Path.GetFullPath(folder));
        }

        public static void Capture(Camera cam, string folder)
        {
            ExplosionDirector source = Object.FindAnyObjectByType<ExplosionDirector>();
            if (source == null) return;
            Vector3 air = new Vector3(300f, 520f, -1500f), side = new Vector3(0.2f, 0.06f, -1f);
            foreach (ExplosionKind kind in new[] { ExplosionKind.MissileAir, ExplosionKind.DroneKill, ExplosionKind.Secondary, ExplosionKind.PlayerJet })
            {
                ExplosionKind current = kind;
                Sheet(source, cam, folder, kind, air, side, d => d.ExplodeInAir(current, air, new Vector3(40f, 0f, 15f)));
            }

            Vector3 above = new Vector3(0.35f, 0.3f, -0.9f);
            if (ExplosionShots.Hit(ExplosionShots.OpenGround, Vector3.down, out RaycastHit ground))
            {
                Sheet(source, cam, folder, ExplosionKind.Ground, ground.point, above, d => d.ExplodeOnSurface(ground, false));
                Sheet(source, cam, folder, ExplosionKind.WreckCrash, ground.point, above, d => d.ExplodeOnSurface(ground, true));
            }
            if (ExplosionShots.Hit(new Vector3(-900f, 60f, -250f), Vector3.left, out RaycastHit wall))
            {
                Sheet(source, cam, folder, ExplosionKind.Building, wall.point, new Vector3(0.8f, 0.35f, -0.45f), d => d.ExplodeOnSurface(wall, false));
            }
            for (float x = -500f; x > -1400f; x -= 50f)
            {
                if (!ExplosionShots.Hit(new Vector3(x, 900f, -900f), Vector3.down, out RaycastHit water) || water.point.y > -3f) continue;
                Sheet(source, cam, folder, ExplosionKind.Water, water.point, above, d => d.ExplodeOnSurface(water, false));
                break;
            }
        }

        private static void Sheet(ExplosionDirector source, Camera cam, string folder, ExplosionKind kind, Vector3 place, Vector3 side, Action<ExplosionDirector> start)
        {
            Texture2D sheet = new Texture2D(Width * Moments.Length, Height * Distances.Length, TextureFormat.RGB24, false);
            RenderTexture target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.fieldOfView = 60f;
                cam.targetTexture = target;
                ExplosionShots.With(source, start, Moments, moment =>
                {
                    for (int row = 0; row < Distances.Length; row++)
                    {
                        Vector3 eye = place + side.normalized * Distances[row];
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(place + Vector3.up * 40f - eye));
                        cam.Render();
                        RenderTexture.active = target;
                        sheet.ReadPixels(new Rect(0f, 0f, Width, Height), moment * Width, (Distances.Length - 1 - row) * Height);
                    }
                });
                File.WriteAllBytes(Path.Combine(folder, "series_" + kind + ".png"), sheet.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
