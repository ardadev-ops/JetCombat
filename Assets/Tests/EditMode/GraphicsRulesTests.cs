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
    }
}
