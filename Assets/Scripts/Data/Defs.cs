using System;
using UnityEngine;

namespace SoapStudio
{
    // Plain data classes filled from the JSON and CSV files in Assets/Resources/Data.
    // Field names must match the keys in those files.

    [Serializable]
    public class SoapDef
    {
        public string id;
        public string name;
        public int rarity;                 // 0 common, 1 rare, 2 epic, 3 legendary
        public string family = "creamy";   // sound family: creamy, dry_crunchy, glassy, foamy
        public string behaviour = "curl";  // curl, crumble, snap, jelly
        public bool curls = true;
        public float hardness = 0.3f;      // 0 soft .. 1 hard, adds blade drag
        public float curlTightness = 0.5f; // 0 loose .. 1 tight spiral
        public float curlMaxLength = 1.6f; // world units of ribbon before it breaks off
        public float wobble;               // 0 none .. 1 jelly
        public string[] layerColors;       // bottom to top
        public string swirlColor = "#FFFFFF";
        public float swirl;
        public float glitter;
        public float opacity = 1f;
        public float sss = 0.5f;
        public string sssColor = "#FFE2C4";
        public float gloss = 0.35f;
        public string particleSet = "flakes"; // flakes, crumbs, droplets
        public string dustColor = "#FFFFFF";
    }

    [Serializable] public class SoapFile { public SoapDef[] soaps; }

    [Serializable]
    public class ToolLevelDef
    {
        public float width = 0.35f;
        public float sharpness = 0.2f; // reduces drag
        public float trail = 0.2f;     // strength of the flow trail
        public int cost;
    }

    [Serializable]
    public class ToolDef
    {
        public string id;
        public string name;
        public string shape = "knife"; // knife, scraper, rake
        public int blades = 1;
        public int unlockLevel = 1;
        public int price;
        public string bladeColor = "#DDE3EA";
        public string handleColor = "#3A2A22";
        public string trailColor = "#FFF3B0";
        public ToolLevelDef[] levels;
    }

    [Serializable] public class ToolFile { public ToolDef[] tools; }

    public class LevelDef
    {
        public int id;
        public string world;
        public string soap;
        public string mode;   // shave, cube
        public int goal;      // layers to remove
        public string twist;  // none, golden, giant
        public string prize;  // prize id or "auto"
        public int par;       // strokes for a clean run
        public string note;

        public bool IsGolden { get { return twist == "golden"; } }
        public bool IsGiant { get { return twist == "giant"; } }
    }

    [Serializable]
    public class PrizePartDef
    {
        public string p = "sphere"; // sphere, box, cylinder, cone
        public float[] pos;
        public float[] scale;
        public float[] rot;
        public string color = "#FFFFFF";
    }

    [Serializable]
    public class PrizeDef
    {
        public string id;
        public string name;
        public string set;
        public int rarity;
        public PrizePartDef[] parts;
    }

    [Serializable] public class PrizeSetDef { public string id; public string name; }
    [Serializable] public class PrizeFile { public PrizeSetDef[] sets; public PrizeDef[] prizes; }

    [Serializable]
    public class WorldDef
    {
        public string id;
        public string name;
        public int firstLevel = 1;
        public string tableColor = "#E9DCCB";
        public string tableEdgeColor = "#CDB79C";
        public string bgTop = "#BFE3EA";
        public string bgBottom = "#F4EFE6";
        public string lightColor = "#FFF4E2";
        public float lightIntensity = 1.2f;
        public string ambientColor = "#B9C6CF";
        public string ambience = "amb_spa_loop";
    }

    [Serializable] public class WorldFile { public WorldDef[] worlds; }

    [Serializable]
    public class SoundFamilyDef
    {
        public string id;
        public string scrape;
        public string[] snaps;
        public string[] drops;
        public string[] slides;
    }

    [Serializable]
    public class SoundSetFile
    {
        public SoundFamilyDef[] families;
        public string[] global;
    }

    [Serializable] public class StringEntry { public string k; public string v; }
    [Serializable] public class StringFile { public StringEntry[] entries; }

    // ---- balance.json -------------------------------------------------------

    [Serializable]
    public class EconomyBalance
    {
        public int startingCoins;
        public int levelBaseCoins = 40;
        public int levelCoinsPerLevel = 2;
        public int[] starBonusCoins = { 0, 10, 25, 50 };
        public int perfectLayerCoins = 15;
        public int cutCoinsPerLevel = 30;
        public float flowCoinMultiplier = 2f;
        public float goldenMultiplier = 3f;
        public float giantMultiplier = 2f;
        public int rewardedMultiplier = 3;
        public int[] duplicateCoins = { 25, 60, 150, 400 };
        public int[] prizeRarityWeights = { 70, 22, 7, 1 };
        public int goldenPrizeMinRarity = 1;
        public int giantPrizeRarity = 3;
    }

    [Serializable]
    public class StarBalance
    {
        public float threeStar = 0.78f;
        public float twoStar = 0.5f;
        public float cleanWeight = 0.6f;
        public float smoothWeight = 0.4f;
    }

    [Serializable]
    public class FlowBalance
    {
        public float fillPerSecond = 0.2f;
        public float drainPerSecond = 0.4f;
        public float idleDrainPerSecond = 0.06f;
        public float idleGraceSeconds = 1.5f;
        public float smoothLow = 0.45f;
        public float smoothHigh = 0.8f;
        public float exitThreshold = 0.55f;
    }

    [Serializable]
    public class StrokeBalance
    {
        public float franticSpeed = 5.5f;
        public float jerkSensitivity = 2.2f;
        public float smoothTau = 0.25f;
        public float minSpeed = 0.05f;
    }

    [Serializable]
    public class BladeBalance
    {
        public float followRate = 30f;
        public float dragByHardness = 3f;
        public float restTiltDegrees = 30f;
        public float travelTiltDegrees = 16f;
        public float turnRate = 12f;
        public float fingerOffset = 0.035f;
        public float speedForFullScrape = 2.5f;
    }

    [Serializable]
    public class ShaveBalance
    {
        public float sizeX = 1f;
        public float sizeZ = 2.7f;
        public float baseThickness = 0.16f;
        public float layerThickness = 0.035f;
        public float giantScale = 1.2f;
        public float tickSpacing = 0.07f;
        public float curlSegment = 0.024f;
        public int maxCurls = 40;
    }

    [Serializable]
    public class CubeBalance
    {
        public float cubeSize = 0.125f;
        public int countX = 8;
        public int countZ = 20;
        public int giantCountX = 10;
        public int giantCountZ = 24;
        public float gap = 0.05f;
        public float rippleDelay = 0.022f;
        public float popImpulse = 1.5f;
        public int maxPieces = 340;
    }

    [Serializable]
    public class FeelBalance
    {
        public float cutZoomFov = 3.5f;
        public float finalZoomFov = 9f;
        public float finalSlowMoScale = 0.25f;
        public float finalSlowMoSeconds = 0.9f;
        public float wetDullSeconds = 7f;
        public float maxDropSoundsPerSecond = 14f;
    }

    [Serializable]
    public class HapticBalance
    {
        public float tickIntensity = 0.35f;
        public float scrapeIntensity = 0.22f;
        public float finalPulseIntensity = 1f;
        public float finalPulseSeconds = 0.18f;
    }

    [Serializable]
    public class AdBalance
    {
        public int interstitialMinIntervalSec = 60;
        public int interstitialStartLevel = 4;
        public int interstitialEveryNLevels = 2;
        public float mockAdSeconds = 3f;
    }

    [Serializable]
    public class PrivacyBalance
    {
        public int childAgeBelow = 13;
        public bool analyticsForChildren;
        public int attPromptAfterLevel = 3;
    }

    [Serializable]
    public class GoldenLook
    {
        public string[] layerColors = { "#C98A12", "#E9B62E", "#F8D768" };
        public float glitter = 0.85f;
        public string sssColor = "#FFD27A";
        public float gloss = 0.75f;
    }

    [Serializable]
    public class ProductDef
    {
        public string id;
        public string type = "consumable"; // consumable, non_consumable, subscription
        public string price = "$0.99";
        public int gems;
    }

    [Serializable]
    public class BalanceDef
    {
        public EconomyBalance economy = new EconomyBalance();
        public StarBalance stars = new StarBalance();
        public FlowBalance flow = new FlowBalance();
        public StrokeBalance stroke = new StrokeBalance();
        public BladeBalance blade = new BladeBalance();
        public ShaveBalance shave = new ShaveBalance();
        public CubeBalance cube = new CubeBalance();
        public FeelBalance feel = new FeelBalance();
        public HapticBalance haptics = new HapticBalance();
        public AdBalance ads = new AdBalance();
        public PrivacyBalance privacy = new PrivacyBalance();
        public GoldenLook goldenLook = new GoldenLook();
        public ProductDef[] products = new ProductDef[0];
    }

    public static class ColorUtil
    {
        public static Color Hex(string hex, Color fallback)
        {
            Color c;
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out c)) return c;
            return fallback;
        }

        public static Color Hex(string hex) { return Hex(hex, Color.white); }
    }
}
