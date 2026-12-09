using UnityEngine;

namespace SoapStudio
{
    /// <summary>Shared references to the systems GameBootstrap creates.</summary>
    public static class Game
    {
        public static GameDatabase Db;
        public static SaveSystem SaveSystem;
        public static Economy Economy;
        public static AudioEngine Audio;
        public static HapticsDirector Haptics;
        public static FxDirector Fx;
        public static CameraDirector Cam;
        public static WorldView World;
        public static UIManager UI;
        public static LevelController Level;
        public static PrivacyManager Privacy;
        public static AdPolicy AdPolicy;

        public static SaveData Save { get { return SaveSystem != null ? SaveSystem.Data : null; } }
        public static BalanceDef Balance { get { return Db != null ? Db.Balance : null; } }

        public static string T(string key) { return Db != null ? Db.Text(key) : key; }
        public static string T(string key, params object[] args) { return Db != null ? Db.Text(key, args) : key; }

        /// <summary>Saves locally and sends a copy to cloud save.</summary>
        public static void Persist()
        {
            if (SaveSystem == null) return;
            SaveSystem.Save();
            if (Services.Cloud != null && Services.Cloud.IsAvailable)
                Services.Cloud.Push(SaveSystem.ToJson(SaveSystem.Data), null);
        }

        public static void Clear()
        {
            Db = null; SaveSystem = null; Economy = null; Audio = null; Haptics = null; Fx = null; Cam = null;
            World = null; UI = null; Level = null; Privacy = null; AdPolicy = null;
        }
    }
}
