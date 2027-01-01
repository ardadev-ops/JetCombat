using JetWars.Rendering;
using JetWars.UI;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class GraphicsRulesTests
    {
        [Test]
        public void PixelRules_FindImpossibleColours()
        {
            Assert.IsTrue(PixelRules.IsInvalid(float.NaN, 0f, 0f));
            Assert.IsTrue(PixelRules.IsInvalid(0f, float.PositiveInfinity, 0f));
            Assert.IsTrue(PixelRules.IsInvalid(0f, 0f, -0.5f));
            Assert.IsFalse(PixelRules.IsInvalid(0f, 1f, 120f));
        }

        [Test]
        public void HudHelp_CoversNeitherStatusNorRadar()
        {
            foreach (float width in new[] { 1440f, 1728f, 1920f, 2520f })
            {
                Rect help = HudLayout.Help(width, 1080f, 90f);
                Assert.Greater(help.x, HudLayout.Margin + HudLayout.StatusWidth);
                Assert.Less(help.x + help.width, width - HudLayout.Margin - HudLayout.RadarRadius * 2f);
                Assert.Less(help.y + help.height, 1080f);
            }
        }

        [Test]
        public void CloudQuality_LowerLevels_DoLessWork()
        {
            CloudSettings low = CloudQuality.For(CloudLevel.Low), medium = CloudQuality.For(CloudLevel.Medium), high = CloudQuality.For(CloudLevel.High);
            Assert.Less(low.Steps, medium.Steps);
            Assert.Less(medium.Steps, high.Steps);
            Assert.Less(low.DetailDistance, high.DetailDistance);
            Assert.Greater(low.Downsample, high.Downsample);
        }

        [Test]
        public void CloudQuality_Next_VisitsEveryLevel()
        {
            Assert.AreEqual(CloudLevel.Medium, CloudQuality.Next(CloudLevel.Low));
            Assert.AreEqual(CloudLevel.High, CloudQuality.Next(CloudLevel.Medium));
            Assert.AreEqual(CloudLevel.Low, CloudQuality.Next(CloudLevel.High));
        }

        [Test]
        public void MotionBlur_PausesWhileAimingAndWhenSwitchedOff()
        {
            Assert.AreEqual(0.2f, MotionBlurRule.Strength(true, false, 0.2f), 0.001f);
            Assert.AreEqual(0f, MotionBlurRule.Strength(true, true, 0.2f), 0.001f);
            Assert.AreEqual(0f, MotionBlurRule.Strength(false, false, 0.2f), 0.001f);
        }

        [Test]
        public void FrameStats_ReportsAverageAndSlowFrames()
        {
            FrameStats stats = new FrameStats(200);
            for (int i = 0; i < 98; i++) stats.Add(10f);
            stats.Add(60f);
            stats.Add(60f);
            Assert.AreEqual(11f, stats.Average, 0.001f);
            Assert.AreEqual(60f, stats.Percentile(0.99f), 0.001f);
            Assert.AreEqual(10f, stats.Percentile(0.5f), 0.001f);
        }

        [Test]
        public void FrameStats_IgnoresEmptyAndSurplusSamples()
        {
            FrameStats stats = new FrameStats(1);
            Assert.AreEqual(0f, stats.Percentile(0.99f), 0.001f);
            stats.Add(0f);
            stats.Add(5f);
            stats.Add(50f);
            Assert.AreEqual(1, stats.Count);
            Assert.AreEqual(5f, stats.Average, 0.001f);
        }

        [Test]
        public void QualityLadder_SpendsScaleBeforeVisualDetails()
        {
            QualityLadder ladder = new QualityLadder(0.7f);
            QualityDecision d = ladder.Decide(6f, 6f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
            Assert.AreEqual(0.65f, d.RenderScale, 0.001f);
            Assert.AreEqual(CloudLevel.High, d.Clouds);
            Assert.IsTrue(d.Ssao);
            Assert.IsTrue(d.MotionBlur);
            Assert.IsTrue(d.Shadows);
        }

        [Test]
        public void QualityLadder_KeepsPictureWhenGraphicsCardIsNotTheProblem()
        {
            // VSync at 144 Hz or a busy processor: long frames, but little work for the graphics card.
            QualityLadder ladder = new QualityLadder(0.7f);
            for (int i = 0; i < 20; i++)
            {
                QualityDecision d = ladder.Decide(6.9f, 4.8f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
                Assert.AreEqual(0.7f, d.RenderScale, 0.001f);
                Assert.IsTrue(d.Shadows);
            }
        }

        [Test]
        public void QualityLadder_WaitsForHeadroomBeforeRestoring()
        {
            QualityLadder ladder = new QualityLadder(0.45f);
            ladder.Decide(8f, 8f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
            Assert.AreEqual(1, ladder.Tier);
            for (int i = 0; i < 2; i++)
                ladder.Decide(4f, 4f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
            Assert.AreEqual(1, ladder.Tier);
            ladder.Decide(4f, 4f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
            Assert.AreEqual(0, ladder.Tier);
        }

        [Test]
        public void Mood_TintsWithoutChangingBrightness()
        {
            // Alpha 1 in the fourth number once made every shadow five times brighter.
            Vector4 wheel = WeatherGrade.Wheel(new Color(0.9f, 1f, 1.2f, 1f));
            Assert.AreEqual(0f, wheel.w);
            Assert.AreEqual(1f, Linear(wheel.x) * 0.2126f + Linear(wheel.y) * 0.7152f + Linear(wheel.z) * 0.0722f, 0.002f);
            Assert.Greater(wheel.z, wheel.x);

            static float Linear(float gamma) => Mathf.GammaToLinearSpace(gamma);
        }

        [Test]
        public void Mood_WithoutValues_ChangesNothing()
        {
            Assert.AreEqual(new Vector4(1f, 1f, 1f, 0f), WeatherGrade.Wheel(default));
            Mood half = Mood.Lerp(default, new Mood { Saturation = -20f, Shadows = new Color(0.8f, 1f, 1.2f) }, 0.5f);
            Assert.AreEqual(-10f, half.Saturation, 0.001f);
            Assert.Greater(half.Shadows.b, half.Shadows.r);
        }

        [Test]
        public void Sunbeams_GetCheaperWithTheQuality_ButNeverVanish()
        {
            int high = CloudQuality.For(CloudLevel.High).ShaftSteps, medium = CloudQuality.For(CloudLevel.Medium).ShaftSteps, low = CloudQuality.For(CloudLevel.Low).ShaftSteps;
            Assert.Greater(high, medium);
            Assert.Greater(medium, low);
            Assert.Greater(low, 0);
        }

        [Test]
        public void QualityLadder_DropsTheMirrorInTheWaterFirst()
        {
            QualityLadder ladder = new QualityLadder(0.45f);
            Assert.IsTrue(ladder.Decision(CloudLevel.High, true).Mirror);
            QualityDecision d = ladder.Decide(8f, 8f, 5f, 0.45f, 0.75f, CloudLevel.High, true);
            Assert.IsFalse(d.Mirror);
            Assert.IsTrue(d.Ssao);
            Assert.AreEqual(CloudLevel.High, d.Clouds);
        }

        [Test]
        public void Mirror_FadesOutWithHeightAndDistance()
        {
            Assert.AreEqual(1f, MirrorRules.Strength(30f, 0f));
            Assert.AreEqual(0.5f, MirrorRules.Strength(300f, 0f), 0.001f);
            Assert.AreEqual(0f, MirrorRules.Strength(420f, 0f));
            Assert.AreEqual(0f, MirrorRules.Strength(30f, 5000f));
            Assert.AreEqual(0f, MirrorRules.Strength(-2f, 0f));
            Assert.AreEqual(0f, MirrorRules.Strength(30f, float.PositiveInfinity));
        }

        [Test]
        public void Mirror_FindsOnlyWaterInView()
        {
            GameObject go = new GameObject("eye");
            Camera eye = go.AddComponent<Camera>();
            eye.farClipPlane = 5000f;
            go.transform.position = new Vector3(0f, 30f, 0f);
            Plane[] view = new Plane[6];
            GeometryUtility.CalculateFrustumPlanes(eye, view);
            Bounds ahead = new Bounds(new Vector3(0f, 0f, 1000f), new Vector3(400f, 1f, 400f)), behind = new Bounds(new Vector3(0f, 0f, -300f), new Vector3(100f, 1f, 100f));
            Assert.AreEqual(Vector3.Distance(go.transform.position, new Vector3(0f, 0.5f, 800f)), MirrorRules.NearestInView(view, new[] { behind, ahead }, go.transform.position), 0.1f);
            Assert.IsTrue(float.IsInfinity(MirrorRules.NearestInView(view, new[] { behind }, go.transform.position)));
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Mirror_LooksAlongTheReflectedRay()
        {
            Quaternion look = Quaternion.Euler(12f, 40f, 25f);
            MirrorRules.Place(new Vector3(5f, 30f, 7f), look, -1f, out Vector3 position, out Quaternion mirrored);
            Assert.AreEqual(-32f, position.y, 0.001f);
            Vector3 straight = look * Vector3.forward, below = mirrored * Vector3.forward;
            Assert.AreEqual(0f, Vector3.Distance(new Vector3(straight.x, -straight.y, straight.z), below), 0.001f);
            // Left stays left, so triangles keep their front sides.
            Vector3 right = look * Vector3.right, mirroredRight = mirrored * Vector3.right;
            Assert.AreEqual(0f, Vector3.Distance(new Vector3(right.x, -right.y, right.z), mirroredRight), 0.001f);
        }

        [Test]
        public void StreetShade_IsDarkBelowAndOpenAtTheRoofs()
        {
            Assert.AreEqual(1f, StreetShade.Sky(100f, 90f, 20f), 0.001f, "above the roofs");
            float last = -1f;
            for (float y = 0f; y <= 90f; y += 10f)
            {
                float sky = StreetShade.Sky(y, 90f, 20f);
                Assert.Greater(sky, last);
                last = sky;
            }
            Assert.Less(StreetShade.Sky(0f, 90f, 20f), 0.3f);
            // The stored distance gives back the share of sky it was made from.
            foreach (float sky in new[] { 0.2f, 0.5f, 0.8f, 0.95f })
            {
                float roofs = 60f, gap = StreetShade.Gap(ref roofs, sky);
                Assert.AreEqual(sky, StreetShade.Sky(0f, roofs, gap), 0.01f);
                Assert.LessOrEqual(gap, StreetShade.WidestGap);
            }
        }

        [Test]
        public void StreetShade_WithoutHousesIsWhite()
        {
            // Meshes without colours are white; that has to mean: nothing around, nothing tinted.
            Assert.AreEqual(StreetShade.Open, StreetShade.Pack(0f, StreetShade.WidestGap, 0));
            Assert.Less(StreetShade.Pack(0f, 10f, 123456789).b, 251);
            Assert.Less(StreetShade.Pack(0f, 10f, -5).a, 251);
        }
    }
}
