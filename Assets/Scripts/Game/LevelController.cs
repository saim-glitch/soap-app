using UnityEngine;

namespace SoapStudio
{
    public sealed class LevelResult
    {
        public int levelNumber;
        public LevelDef level;
        public int stars;
        public int strokes;
        public float seconds;
        public int perfectLayers;
        public float smoothness;
        public LevelReward reward;
        public PrizeDef prize;
        public bool prizeDuplicate;
        public int duplicateCoins;
        public string unlockedSoapName;
        public string unlockedToolName;
    }

    /// <summary>
    /// Runs one level: builds the soap, turns blade strokes into cuts, and turns cuts
    /// into sound, haptics, effects, flow and coins. Feedback for a cut is issued in
    /// the same frame as the input that caused it. There is no timer and no way to
    /// fail: a level ends when the soap is cut and always pays out.
    /// </summary>
    public sealed class LevelController : MonoBehaviour, IBladeListener, ICutListener
    {
        enum State { Idle, Playing, Finishing, Reveal, Results }

        BladeController blade;
        Transform soapRoot, piecesRoot;
        ICutMode mode;
        State state = State.Idle;

        int levelNumber;
        LevelDef level;
        SoapDef soap;
        PrizeDef prizeDef;
        GameObject prizeObject;
        StrokeAnalyzer analyzer;
        FlowMeter flow;
        Color dustColor = Color.white;
        bool glittery;

        float startTime, biteSmoothed, lastProgress, cutCoins;
        int lastMoveFrame = -1;
        bool cutSinceStrokeBegan, anyCutThisLevel;
        Vector3 lastTravel = Vector3.forward;

        public int LevelNumber { get { return levelNumber; } }
        public LevelDef Level { get { return level; } }
        public bool IsPlaying { get { return state == State.Playing; } }
        public FlowMeter Flow { get { return flow; } }
        public StrokeAnalyzer Analyzer { get { return analyzer; } }

        public void Init(BladeController bladeController)
        {
            blade = bladeController;
            soapRoot = new GameObject("SoapRoot").transform;
            soapRoot.SetParent(transform, false);
            piecesRoot = new GameObject("Pieces").transform;
            piecesRoot.SetParent(transform, false);
        }

        // ---- level life cycle -----------------------------------------------------

        public void StartLevel(int number)
        {
            Teardown();
            CameraDirector.RestoreTime();

            var db = Game.Db;
            levelNumber = Mathf.Max(1, number);
            level = db.LevelForNumber(levelNumber);
            soap = db.Soap(level.soap) ?? db.Soaps[0];
            GoldenLook golden = level.IsGolden ? db.Balance.goldenLook : null;
            dustColor = ColorUtil.Hex(soap.dustColor);
            glittery = golden != null || soap.glitter > 0.3f;

            Game.World.Apply(db.World(level.world) ?? db.Worlds[0]);

            var ctx = new LevelContext
            {
                level = level, soap = soap, balance = db.Balance, golden = golden,
                parent = soapRoot, piecesRoot = piecesRoot, listener = this
            };
            if (level.mode == "cube") mode = soapRoot.gameObject.AddComponent<CubeMode>();
            else mode = soapRoot.gameObject.AddComponent<ShaveMode>();
            mode.Build(ctx);

            prizeDef = Game.Economy.RollPrize(level);
            if (prizeDef != null)
            {
                prizeObject = PrizeFactory.Create(prizeDef);
                prizeObject.transform.SetParent(transform, false);
                prizeObject.transform.position = mode.PrizeAnchor;
                prizeObject.transform.localScale = Vector3.one * mode.PrizeHiddenHeight;
            }

            analyzer = new StrokeAnalyzer(db.Balance.stroke);
            flow = new FlowMeter(db.Balance.flow);
            biteSmoothed = 0f; lastProgress = 0f; cutCoins = 0f;
            anyCutThisLevel = false;
            startTime = Time.unscaledTime;

            Game.Audio.SetFamily(soap.family);
            Game.Haptics.SetFamily(soap.family);
            Game.Fx.ClearAll();

            ApplyTool();
            Bounds bounds = mode.WorldBounds;
            blade.SetVisible(true);
            blade.ResetTo(new Vector3(bounds.center.x, bounds.max.y, bounds.min.z - 0.12f));
            Game.Cam.Frame(bounds);

            Game.Economy.UnlockSoapIfNew(soap.id, levelNumber);
            AnalyticsEvents.LevelStart(levelNumber, level, Game.Save.selectedTool);
            Game.UI.Hud.BeginLevel(levelNumber, level, soap);
            Game.UI.ShowHome();
            state = State.Playing;
        }

        /// <summary>Re-reads the selected tool and its upgrade level (after a purchase or settings change).</summary>
        public void ApplyTool()
        {
            ToolDef tool = Game.Economy.SelectedTool;
            if (tool != null) blade.SetTool(tool, Game.Economy.ToolLevel(tool.id), Game.Save.settings.leftHanded);
        }

        void Teardown()
        {
            if (mode != null) { mode.Teardown(); mode = null; }
            if (prizeObject != null) { Destroy(prizeObject); prizeObject = null; }
            state = State.Idle;
        }

        // ---- IBladeListener -----------------------------------------------------

        public bool AcceptsInput { get { return state == State.Playing && Game.UI != null && !Game.UI.ModalOpen; } }
        public float Hardness { get { return soap != null ? soap.hardness : 0.3f; } }
        public Bounds PlayBounds { get { return mode != null ? mode.WorldBounds : new Bounds(Vector3.zero, Vector3.one); } }

        public float SurfaceY(Vector3 worldPosition, bool stroking)
        {
            return mode != null ? mode.SurfaceY(worldPosition, stroking) : 0f;
        }

        public void OnStrokeBegin(BladePose pose)
        {
            if (mode == null) return;
            cutSinceStrokeBegan = false;
            analyzer.BeginStroke();
            mode.StrokeBegin(pose);
            Game.UI.OnPlayStarted();
        }

        public float OnStrokeMove(BladePose from, BladePose to, float dt)
        {
            if (mode == null) return 0f;
            float bite = mode.StrokeMove(from, to, dt);
            bool cutting = bite > 0.02f;
            Vector3 delta = to.position - from.position;
            analyzer.AddSample(new Vector2(delta.x, delta.z), dt, cutting);
            lastTravel = to.travel;
            lastMoveFrame = Time.frameCount;
            // Rise at once so the first frame of a cut is already audible; fall a little slower.
            biteSmoothed = bite > biteSmoothed ? bite : Mathf.Lerp(biteSmoothed, bite, 1f - Mathf.Exp(-12f * dt));
            if (cutting)
            {
                cutSinceStrokeBegan = true;
                anyCutThisLevel = true;
                DriveContinuousFeedback(); // same frame as the input
            }
            return bite;
        }

        public void OnStrokeEnd(BladePose pose)
        {
            if (mode != null) mode.StrokeEnd(pose);
            if (analyzer != null) analyzer.EndStroke();
            biteSmoothed = 0f;
            Game.Audio.StopScrape();
            Game.Haptics.StopScrape();
            Game.UI.Hud.SetStrokes(analyzer != null ? analyzer.StrokeCount : 0);

            // First launch: the age question comes after the first real cut, so the
            // player is cutting within seconds of opening the app.
            if (cutSinceStrokeBegan && state == State.Playing && !Game.Privacy.IsResolved && !Game.Privacy.IsFlowRunning)
                Game.Privacy.RunFirstTimeFlow(null);
        }

        // ---- ICutListener -------------------------------------------------------

        public void OnCutTick(Vector3 worldPosition, float intensity, Color color)
        {
            Game.Audio.PlaySnap(blade.Pan, intensity);
            Game.Haptics.Tick(intensity);
            Game.Fx.Flakes(worldPosition, lastTravel, color, soap.particleSet, 3);
            Game.Fx.Dust(worldPosition, dustColor, 1);
            if (glittery || (flow != null && flow.InFlow)) Game.Fx.Glints(worldPosition, 1, new Color(1f, 0.96f, 0.75f, 1f));
        }

        public void OnUnitsRemoved(int units) { }

        public void OnLevelsChanged(int minLevel, int maxLevel, Vector3 worldPosition)
        {
            bool perfect;
            int completed = analyzer.NotifyLevels(minLevel, maxLevel, out perfect);
            if (completed <= 0 || !perfect) return;
            Game.Audio.PlayUi("chime_perfect_layer");
            Game.Haptics.Tick(1f);
            Game.Fx.Glints(worldPosition + Vector3.up * 0.1f, 10, new Color(1f, 0.95f, 0.7f, 1f), 0.3f);
            Game.UI.Hud.Toast(Game.T("hud.perfect"));
        }

        // ---- per frame ----------------------------------------------------------

        void DriveContinuousFeedback()
        {
            float speed01 = Mathf.Clamp01(blade.Speed / Mathf.Max(0.1f, Game.Balance.blade.speedForFullScrape));
            Game.Audio.SetScrape(biteSmoothed, speed01, blade.Pan);
            Game.Haptics.Scrape(biteSmoothed * Mathf.Lerp(0.35f, 1f, speed01));
        }

        void Update()
        {
            if (mode == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            mode.Tick(Time.deltaTime);

            // The finger is down but not moving: let the scrape die away.
            if (lastMoveFrame != Time.frameCount) biteSmoothed = Mathf.Lerp(biteSmoothed, 0f, 1f - Mathf.Exp(-10f * dt));
            bool cutting = state == State.Playing && blade.IsStroking && biteSmoothed > 0.05f;

            if (blade.IsStroking && state == State.Playing) DriveContinuousFeedback();
            Game.Cam.SetCutting(cutting, blade.Position);

            bool flowEnabled = Services.Remote == null || Services.Remote.GetBool("feature_flow_meter", true);
            if (flowEnabled && state == State.Playing)
            {
                flow.Update(dt, cutting, analyzer.CurrentSmoothness);
                if (flow.JustEntered)
                {
                    Game.Audio.PlayUi("flow_full");
                    Game.Haptics.Tick(1f);
                    Game.UI.Hud.Toast(Game.T("hud.inflow", Game.Balance.economy.flowCoinMultiplier.ToString("0.#")));
                }
            }
            bool inFlow = flowEnabled && flow.InFlow && state == State.Playing;
            Game.Audio.SetFlow(inFlow);
            blade.SetFlowTrail(inFlow);

            // Coins grow with soap removed; full flow multiplies them.
            float progress = mode.Progress;
            if (progress > lastProgress)
            {
                float mult = inFlow ? Game.Balance.economy.flowCoinMultiplier : 1f;
                cutCoins += (progress - lastProgress) * Game.Balance.economy.cutCoinsPerLevel * mult;
                lastProgress = progress;
            }
            Game.UI.Hud.SetProgress(progress, flow.Value, inFlow, Mathf.FloorToInt(cutCoins));

            if (state == State.Playing && mode.IsComplete) Finish();
        }

        // ---- finishing ------------------------------------------------------------

        void Finish()
        {
            state = State.Finishing;
            Game.Audio.StopScrape();
            Game.Haptics.StopScrape();
            Game.Audio.SetFlow(false);
            Game.Audio.PlayUi("final_cut_whoosh");
            Game.Haptics.FinalPulse();
            Game.Fx.Glints(blade.Position + Vector3.up * 0.05f, 14, Color.white, 0.25f);
            Game.Cam.FinalCut(blade.Position, Reveal);
        }

        void Reveal()
        {
            if (state != State.Finishing) return;
            state = State.Reveal;
            blade.SetVisible(false);
            Game.UI.Hud.SetVisible(false);
            Bounds b = mode.WorldBounds;
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3(Random.Range(b.min.x, b.max.x), b.min.y + 0.08f, Random.Range(b.min.z, b.max.z));
                Game.Fx.Dust(p, dustColor, 2);
            }
            mode.Dissolve(0.45f);
            bool reduce = Game.Save.settings.reduceMotion;
            if (prizeObject == null) { ShowResults(); return; }
            PrizeReveal.Play(prizeObject, mode.PrizeAnchor, mode.PrizeHiddenHeight, prizeDef.rarity, reduce, ShowResults);
        }

        void ShowResults()
        {
            if (state != State.Reveal) return;
            state = State.Results;
            var save = Game.Save;
            var eco = Game.Economy;

            float cleanliness = level.mode == "cube"
                ? StrokeAnalyzer.StrokeEfficiency(analyzer.StrokeCount, level.par)
                : StrokeAnalyzer.ShaveCleanliness(analyzer.PerfectLayers, analyzer.LayersCompleted);
            float smoothness = analyzer.AverageSmoothness;
            int stars = StrokeAnalyzer.ComputeStars(cleanliness, smoothness, Game.Balance.stars);

            var result = new LevelResult
            {
                levelNumber = levelNumber, level = level, stars = stars, strokes = analyzer.StrokeCount,
                seconds = Time.unscaledTime - startTime, perfectLayers = analyzer.PerfectLayers, smoothness = smoothness,
                prize = prizeDef
            };
            result.reward = eco.ComputeReward(levelNumber, level, stars, analyzer.PerfectLayers, Mathf.FloorToInt(cutCoins));
            result.duplicateCoins = eco.AwardPrize(prizeDef, levelNumber, out result.prizeDuplicate);
            eco.AddCoins(result.reward.total);

            save.SetStars(levelNumber, stars);
            save.levelsCompleted++;
            save.tutorialDone = true;
            bool advanced = levelNumber >= save.nextLevel;
            if (advanced) save.nextLevel = levelNumber + 1;

            // Tell the player about anything the next level number opens up.
            if (advanced)
            {
                foreach (var tool in Game.Db.Tools)
                    if (tool.unlockLevel == save.nextLevel && !eco.IsToolOwned(tool.id)) result.unlockedToolName = tool.name;
                LevelDef next = Game.Db.LevelForNumber(save.nextLevel);
                if (next != null && !save.unlockedSoaps.Contains(next.soap))
                {
                    SoapDef nextSoap = Game.Db.Soap(next.soap);
                    if (nextSoap != null) result.unlockedSoapName = nextSoap.name;
                }
            }

            Game.AdPolicy.NoteLevelCompleted();
            AnalyticsEvents.LevelComplete(levelNumber, level, result.seconds, result.strokes, stars,
                result.perfectLayers, smoothness, result.reward.total);
            Game.Persist();
            if (Services.Analytics != null) Services.Analytics.Flush();
            Game.UI.Results.Show(result, ClaimTriple, NextLevel);
        }

        void ClaimTriple(LevelResult result, System.Action<bool> onDone)
        {
            AdsFlow.Rewarded(AdsFlow.PlacementTripleReward, earned =>
            {
                if (earned)
                {
                    int extra = result.reward.total * (Game.Balance.economy.rewardedMultiplier - 1);
                    Game.Economy.AddCoins(extra);
                    AnalyticsEvents.RewardClaimed(AdsFlow.PlacementTripleReward, extra);
                    Game.Persist();
                }
                if (onDone != null) onDone(earned);
            });
        }

        void NextLevel()
        {
            if (state != State.Results) return;
            state = State.Idle;
            int completed = levelNumber;
            // Tracking prompt first (once, after the configured level), then an ad if the rules allow one.
            Game.Privacy.MaybeAskTracking(completed, () =>
                AdsFlow.InterstitialBetweenLevels(completed, () =>
                {
                    Game.UI.Results.Hide();
                    StartLevel(Game.Save.nextLevel);
                }));
        }

        void OnDestroy() { CameraDirector.RestoreTime(); }
    }
}
