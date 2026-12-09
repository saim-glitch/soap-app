using NUnit.Framework;
using UnityEngine;

namespace SoapStudio.Tests
{
    public class StrokeAnalyzerTests
    {
        const float Dt = 1f / 60f;

        static StrokeAnalyzer NewAnalyzer() { return new StrokeAnalyzer(new StrokeBalance()); }

        static void Feed(StrokeAnalyzer a, System.Func<int, Vector2> velocityAt, int frames)
        {
            a.BeginStroke();
            for (int i = 0; i < frames; i++) a.AddSample(velocityAt(i) * Dt, Dt, true);
            a.EndStroke();
        }

        [Test]
        public void SteadyStrokeScoresAsSmooth()
        {
            var a = NewAnalyzer();
            Feed(a, i => new Vector2(0f, 1.5f), 120);
            Assert.Greater(a.AverageSmoothness, 0.95f);
            Assert.Greater(a.CurrentSmoothness, 0.95f);
        }

        [Test]
        public void GentleCurveStillScoresAsSmooth()
        {
            var a = NewAnalyzer();
            Feed(a, i => new Vector2(Mathf.Sin(i * 0.02f), Mathf.Cos(i * 0.02f)) * 1.5f, 180);
            Assert.Greater(a.AverageSmoothness, 0.85f);
        }

        [Test]
        public void JerkyStrokeScoresLow()
        {
            var a = NewAnalyzer();
            Feed(a, i => new Vector2(i % 2 == 0 ? 1.5f : -1.5f, i % 3 == 0 ? 2.5f : 0.3f), 120);
            Assert.Less(a.AverageSmoothness, 0.4f);
        }

        [Test]
        public void SpeedAloneDoesNotRaiseTheScore()
        {
            var slow = NewAnalyzer();
            var fast = NewAnalyzer();
            Feed(slow, i => new Vector2(0f, 0.8f), 120);
            Feed(fast, i => new Vector2(0f, 3.5f), 120);
            Assert.AreEqual(slow.AverageSmoothness, fast.AverageSmoothness, 0.02f);
        }

        [Test]
        public void FranticSpeedIsPenalised()
        {
            var calm = NewAnalyzer();
            var frantic = NewAnalyzer();
            var tuning = new StrokeBalance();
            Feed(calm, i => new Vector2(0f, 2f), 120);
            Feed(frantic, i => new Vector2(0f, tuning.franticSpeed * 1.8f), 120);
            Assert.Less(frantic.AverageSmoothness, calm.AverageSmoothness - 0.3f);
        }

        [Test]
        public void ScoreDoesNotDependOnFrameRate()
        {
            var at60 = NewAnalyzer();
            var at30 = NewAnalyzer();
            at60.BeginStroke();
            for (int i = 0; i < 240; i++)
            {
                float t = i / 60f;
                at60.AddSample(new Vector2(Mathf.Sin(t * 3f), 1.5f) / 60f, 1f / 60f, true);
            }
            at30.BeginStroke();
            for (int i = 0; i < 120; i++)
            {
                float t = i / 30f;
                at30.AddSample(new Vector2(Mathf.Sin(t * 3f), 1.5f) / 30f, 1f / 30f, true);
            }
            Assert.AreEqual(at60.AverageSmoothness, at30.AverageSmoothness, 0.08f);
        }

        [Test]
        public void StrokesAreCounted()
        {
            var a = NewAnalyzer();
            Feed(a, i => Vector2.up, 10);
            Feed(a, i => Vector2.up, 10);
            Feed(a, i => Vector2.up, 10);
            Assert.AreEqual(3, a.StrokeCount);
        }

        [Test]
        public void StandingStillIsIgnored()
        {
            var a = NewAnalyzer();
            Feed(a, i => Vector2.zero, 60);
            Assert.AreEqual(1f, a.AverageSmoothness, 1e-5f);
        }

        [Test]
        public void PerfectLayerNeedsAFlatSurface()
        {
            var a = NewAnalyzer();
            bool perfect;
            Assert.AreEqual(0, a.NotifyLevels(0, 1, out perfect)); // first strip cut, layer not finished
            Assert.AreEqual(1, a.NotifyLevels(1, 1, out perfect)); // whole layer gone, nothing deeper
            Assert.IsTrue(perfect);
            Assert.AreEqual(0, a.NotifyLevels(1, 3, out perfect)); // dug two layers deeper in one place
            Assert.AreEqual(1, a.NotifyLevels(2, 3, out perfect)); // layer 2 finished but the surface is uneven
            Assert.IsFalse(perfect);
            Assert.AreEqual(2, a.LayersCompleted);
            Assert.AreEqual(1, a.PerfectLayers);
        }

        [Test]
        public void StarsFollowCleanlinessAndSmoothness()
        {
            var b = new StarBalance();
            Assert.AreEqual(3, StrokeAnalyzer.ComputeStars(1f, 1f, b));
            Assert.AreEqual(3, StrokeAnalyzer.ComputeStars(1f, 0.6f, b));
            Assert.AreEqual(2, StrokeAnalyzer.ComputeStars(0.5f, 0.7f, b));
            Assert.AreEqual(1, StrokeAnalyzer.ComputeStars(0f, 0.3f, b));
            Assert.AreEqual(1, StrokeAnalyzer.ComputeStars(0f, 0f, b), "there is no fail state");
        }

        [Test]
        public void CleanlinessAndEfficiencyHelpers()
        {
            Assert.AreEqual(0f, StrokeAnalyzer.ShaveCleanliness(0, 0));
            Assert.AreEqual(0.5f, StrokeAnalyzer.ShaveCleanliness(2, 4), 1e-5f);
            Assert.AreEqual(1f, StrokeAnalyzer.StrokeEfficiency(8, 10));
            Assert.AreEqual(0.5f, StrokeAnalyzer.StrokeEfficiency(20, 10), 1e-5f);
            Assert.AreEqual(0f, StrokeAnalyzer.StrokeEfficiency(40, 10));
        }

        [Test]
        public void HeightGridCutsOneLayerAndTracksProgress()
        {
            var grid = new HeightGrid(1f, 2.7f, 0.3f, 0.035f, 3);
            Assert.AreEqual(HeightGrid.DefaultNX * HeightGrid.DefaultNZ, grid.level.Length);
            int touched;
            // A full width pass down the whole bar at level 1.
            int removed = 0;
            for (float z = -1.4f; z <= 1.4f; z += 0.01f)
                removed += grid.Cut(new Vector2(-0.6f, z), new Vector2(0.6f, z), 0.02f, 1, 0f, out touched);
            Assert.AreEqual(grid.level.Length, removed);
            Assert.AreEqual(1, grid.MinLevel);
            Assert.AreEqual(1, grid.MaxLevel);
            Assert.AreEqual(1f / 3f, grid.Progress, 1e-4f);
            Assert.IsFalse(grid.IsComplete);

            // Going over it again at the same depth removes nothing.
            removed = grid.Cut(new Vector2(-0.6f, 0f), new Vector2(0.6f, 0f), 0.02f, 1, 0f, out touched);
            Assert.AreEqual(0, removed);
            Assert.Greater(touched, 0);
        }

        [Test]
        public void OneStrokeTakesAtMostOneLayerFromEachSpot()
        {
            var grid = new HeightGrid(1f, 2.7f, 0.3f, 0.035f, 4);
            int touched;
            // Dig one spot down two layers with two strokes.
            for (int s = 0; s < 2; s++)
            {
                grid.BeginStroke();
                grid.Cut(new Vector2(0f, 0f), new Vector2(0f, 0.01f), 0.05f, s + 1, 0f, out touched);
            }
            Assert.AreEqual(2, grid.MaxLevel);
            // A stroke that starts in the hole (plane 3) and sweeps over untouched soap
            // takes only the top layer off the untouched part.
            grid.BeginStroke();
            grid.Cut(new Vector2(0f, 0f), new Vector2(0f, 1f), 0.05f, 3, 0f, out touched);
            Assert.AreEqual(3, grid.MaxLevel, "the hole goes one deeper");
            Assert.AreEqual(0, grid.level[grid.Index(HeightGrid.DefaultNX / 2, HeightGrid.DefaultNZ - 1)], "far end untouched");
            int mid = grid.level[grid.Index(HeightGrid.DefaultNX / 2, (int)(HeightGrid.DefaultNZ * 0.8f))];
            Assert.AreEqual(1, mid, "fresh soap loses exactly one layer");
        }

        [Test]
        public void HeightGridReportsOnlyTheTouchedArea()
        {
            var grid = new HeightGrid(1f, 2.7f, 0.3f, 0.035f, 3);
            int touched;
            grid.Cut(new Vector2(-0.1f, 0f), new Vector2(0.1f, 0f), 0.02f, 1, 0f, out touched);
            Assert.IsTrue(grid.HasDirty);
            Assert.Less(grid.DirtyMaxX - grid.DirtyMinX, 14);
            Assert.Less(grid.DirtyMaxZ - grid.DirtyMinZ, 4);
            Assert.AreEqual(0, grid.MinLevel);
            Assert.AreEqual(1, grid.MaxLevel);
            grid.ClearDirty();
            Assert.IsFalse(grid.HasDirty);
        }

        [Test]
        public void FlowFillsWhenSmoothAndDrainsWhenRough()
        {
            var flow = new FlowMeter(new FlowBalance());
            for (int i = 0; i < 60 * 8; i++) flow.Update(Dt, true, 1f);
            Assert.IsTrue(flow.InFlow);
            Assert.AreEqual(1f, flow.Value, 1e-4f);
            for (int i = 0; i < 60 * 3; i++) flow.Update(Dt, true, 0.1f);
            Assert.IsFalse(flow.InFlow);
        }

        [Test]
        public void AnalyticsGateHoldsEventsUntilOpened()
        {
            var mock = new MockAnalyticsService { LogToConsole = false };
            var gate = new GatedAnalytics(mock);
            gate.Track("session_start", null);
            gate.Track("level_start", null);
            Assert.AreEqual(2, gate.HeldCount);
            Assert.AreEqual(0, mock.History.Count, "nothing may be sent before the age answer and consent");
            Assert.IsFalse(mock.IsInitialized, "the kit must not even be started");

            gate.Open(true, "user");
            Assert.AreEqual(0, gate.HeldCount);
            Assert.AreEqual(2, mock.History.Count);
            StringAssert.Contains("session_start", mock.History[0]);
        }

        [Test]
        public void AnalyticsGateDropsEverythingWhenRefused()
        {
            var mock = new MockAnalyticsService { LogToConsole = false };
            var gate = new GatedAnalytics(mock);
            gate.Track("session_start", null);
            gate.Open(false, "user");
            gate.Track("level_start", null);
            Assert.AreEqual(0, gate.HeldCount);
            Assert.AreEqual(0, mock.History.Count);
            Assert.IsFalse(mock.IsInitialized);
        }

        [Test]
        public void InterstitialRulesAreRespected()
        {
            var policy = new AdPolicy(0f);
            policy.NoteLevelCompleted();
            policy.NoteLevelCompleted();
            Assert.IsFalse(policy.ShouldShowInterstitial(3, false, true, 500f, 4, 2, 60f), "none in the first three levels");
            Assert.IsFalse(policy.ShouldShowInterstitial(6, false, true, 30f, 4, 2, 60f), "at least 60 seconds apart");
            Assert.IsFalse(policy.ShouldShowInterstitial(6, false, true, 30f, 4, 2, 5f), "a remote value cannot go under 60 seconds");
            Assert.IsFalse(policy.ShouldShowInterstitial(6, true, true, 500f, 4, 2, 60f), "never after remove ads");
            Assert.IsFalse(policy.ShouldShowInterstitial(6, false, false, 500f, 4, 2, 60f), "ads not started");
            Assert.IsTrue(policy.ShouldShowInterstitial(6, false, true, 500f, 4, 2, 60f));
            policy.NoteInterstitialShown(500f);
            policy.NoteLevelCompleted();
            Assert.IsFalse(policy.ShouldShowInterstitial(7, false, true, 700f, 4, 2, 60f), "every second level");
        }
    }
}
