using System;
using System.Collections;
using System.IO;
using JetWars.Cameras;
using JetWars.Combat;
using JetWars.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace JetWars.Rendering
{
    /// <summary>
    /// Worst case for explosions: eight fires in the picture, then four kills within three seconds,
    /// each with its further explosions and a crash. Measured against the same view without any of
    /// it, at render scale 1. Afterwards hundreds of explosions in a row show whether the number of
    /// objects grows. Started by JetWars > Measure Explosions, not part of the scene.
    /// </summary>
    public sealed class ExplosionBenchmark : MonoBehaviour
    {
        private const string Folder = "Logs/DesignShots/benchmark";
        private const int SoakKills = 300;

        private readonly FrameStats _frame = new FrameStats(8192);
        private Action _finished;

        public void Run(Action finished)
        {
            _finished = finished;
            StartCoroutine(Measure());
        }

        private IEnumerator Measure()
        {
            yield return new WaitForSecondsRealtime(4f); // loading is over, shaders are compiled
            Camera cam = Camera.main;
            ExplosionDirector director = FindAnyObjectByType<ExplosionDirector>();
            if (cam == null || director == null)
            {
                Debug.LogError("[JetWars] Explosion benchmark: build the scene first.");
                Finish();
                yield break;
            }
            ChaseCamera chase = cam.GetComponent<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            PerformanceGuard guard = FindAnyObjectByType<PerformanceGuard>();
            if (guard != null) guard.enabled = false; // it would lower the resolution and hide the cost
            UniversalRenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scaleBefore = pipeline != null ? pipeline.renderScale : 1f;
            int syncBefore = QualitySettings.vSyncCount;
            if (pipeline != null) pipeline.renderScale = 1f;
            QualitySettings.vSyncCount = 0;
            Directory.CreateDirectory(Folder);

            Vector3 centre = new Vector3(900f, 0f, -1800f);
            cam.fieldOfView = 64f;
            Vector3 eye = centre + new Vector3(-60f, 190f, -420f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(centre + Vector3.up * 130f - eye));

            yield return new WaitForSecondsRealtime(1f);
            yield return Sample(6f, null);
            string quiet = Line("ohne Effekte", director);

            for (int i = 0; i < 8; i++) Crash(director, centre + new Vector3(Random.Range(-200f, 200f), 0f, Random.Range(-60f, 260f)));
            yield return new WaitForSecondsRealtime(20f); // the columns have grown to full height
            yield return Sample(5f, null);
            string fires = Line("8 Braende", director);

            int kills = 0, follow = 0;
            bool saved = false;
            yield return Sample(8f, t =>
            {
                if (kills < 4 && t >= kills * 0.9f)
                {
                    kills++;
                    director.ExplodeInAir(ExplosionKind.DroneKill, Place(centre, kills), new Vector3(60f, 0f, 30f));
                }
                if (follow < 16 && t >= 0.5f + follow * 0.25f)
                {
                    follow++;
                    director.ExplodeInAir(ExplosionKind.Secondary, Place(centre, follow % 4 + 1) + Random.insideUnitSphere * 20f, new Vector3(40f, -30f, 20f));
                    if (follow % 4 == 0) Crash(director, Place(centre, follow / 4));
                }
                if (saved || t < 2f) return;
                saved = true;
                StartCoroutine(SavePicture());
            });
            string worst = Line("8 Braende + 4 Abschuesse in 3 s", director);

            int before = director.ObjectCount, most = 0;
            for (int i = 0; i < SoakKills; i++)
            {
                director.ExplodeInAir(ExplosionKind.DroneKill, Place(centre, i % 4 + 1), Vector3.zero);
                if (i % 3 == 0) Crash(director, Place(centre, i % 4 + 1));
                most = Mathf.Max(most, director.ParticleCount);
                if (i % 4 == 3) yield return null;
            }
            string soak = SoakKills + " Abschuesse: Objekte vorher " + before + ", nachher " + director.ObjectCount + ", hoechstens " + most + " Partikel, " + director.FireCount + " Braende";

            string report = "Fall;Bild ms;FPS;1% low FPS;Partikel\n" + quiet + fires + worst + soak + "\n";
            File.WriteAllText(Folder + "/explosionen.csv", report);
            Debug.Log("[JetWars] Explosion benchmark at render scale 1.00, " + Screen.width + "x" + Screen.height + "\n" + report);

            if (pipeline != null) pipeline.renderScale = scaleBefore;
            QualitySettings.vSyncCount = syncBefore;
            if (chase != null) chase.enabled = true;
            if (guard != null) guard.enabled = true;
            Finish();
        }

        private static Vector3 Place(Vector3 centre, int index)
        {
            return centre + new Vector3(-240f + index * 95f, 170f + index % 2 * 50f, index * 35f);
        }

        private static void Crash(ExplosionDirector director, Vector3 above)
        {
            above.y = 1500f;
            if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore)) director.ExplodeOnSurface(hit, true);
        }

        private IEnumerator Sample(float seconds, Action<float> act)
        {
            _frame.Clear();
            float start = Time.realtimeSinceStartup;
            for (float t = 0f; t < seconds; t = Time.realtimeSinceStartup - start)
            {
                act?.Invoke(t);
                yield return null;
                _frame.Add(Time.unscaledDeltaTime * 1000f);
            }
        }

        private string Line(string name, ExplosionDirector director)
        {
            float slow = _frame.Percentile(0.99f), average = _frame.Average;
            return name + ";" + average.ToString("0.00") + ";" + (average > 0f ? 1000f / average : 0f).ToString("0") + ";"
                + (slow > 0f ? 1000f / slow : 0f).ToString("0") + ";" + director.ParticleCount + "\n";
        }

        private static IEnumerator SavePicture()
        {
            yield return new WaitForEndOfFrame();
            Texture2D image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/explosionen_stress.png", image.EncodeToPNG());
            Destroy(image);
        }

        private void Finish()
        {
            _finished?.Invoke();
            Destroy(gameObject);
        }
    }
}
