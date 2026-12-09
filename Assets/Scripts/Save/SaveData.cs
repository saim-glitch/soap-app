using System;
using System.Collections.Generic;

namespace SoapStudio
{
    [Serializable] public class ToolProgress { public string id; public int level; }
    [Serializable] public class PrizeCount { public string id; public int count; }

    [Serializable]
    public class SettingsData
    {
        public float cutVolume = 1f;
        public float dropVolume = 0.9f;
        public float ambienceVolume = 0.5f;
        public float musicVolume = 0.6f;
        public bool hapticsEnabled = true;
        public float hapticStrength = 0.8f;
        public bool leftHanded;
        public bool reduceMotion;
    }

    [Serializable]
    public class PrivacyData
    {
        public bool ageAnswered;
        public bool isChild;
        public bool consentRequired;
        public bool consentAnswered;
        public bool analyticsConsent;
        public bool personalizedAds;
        public bool trackingAsked;
        public bool trackingAllowed;
    }

    /// <summary>Everything that is saved for one player. Bump SaveSystem.CurrentVersion when the shape changes.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveSystem.CurrentVersion;
        public string installId = "";
        public long createdUtcTicks;
        public long savedUtcTicks;

        public int coins;
        public int gems;
        public int keys;

        public int nextLevel = 1;
        public List<int> levelStars = new List<int>();
        public int levelsCompleted;
        public int sessions;
        public double playSeconds;
        public bool tutorialDone;
        public bool removeAds;

        public List<string> unlockedSoaps = new List<string>();
        public List<ToolProgress> tools = new List<ToolProgress>();
        public string selectedTool = "";
        public List<PrizeCount> prizes = new List<PrizeCount>();

        public SettingsData settings = new SettingsData();
        public PrivacyData privacy = new PrivacyData();

        public int StarsFor(int levelNumber)
        {
            int i = levelNumber - 1;
            return i >= 0 && i < levelStars.Count ? levelStars[i] : 0;
        }

        public void SetStars(int levelNumber, int stars)
        {
            int i = levelNumber - 1;
            if (i < 0) return;
            while (levelStars.Count <= i) levelStars.Add(0);
            if (stars > levelStars[i]) levelStars[i] = stars;
        }

        public ToolProgress Tool(string id)
        {
            for (int i = 0; i < tools.Count; i++) if (tools[i].id == id) return tools[i];
            return null;
        }

        public int PrizeOwned(string id)
        {
            for (int i = 0; i < prizes.Count; i++) if (prizes[i].id == id) return prizes[i].count;
            return 0;
        }

        public void AddPrize(string id)
        {
            for (int i = 0; i < prizes.Count; i++) if (prizes[i].id == id) { prizes[i].count++; return; }
            prizes.Add(new PrizeCount { id = id, count = 1 });
        }
    }
}
