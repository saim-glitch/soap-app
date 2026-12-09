using System;
using System.IO;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Local save with a version number. Writes go to a temporary file first and the
    /// previous good file is kept as a backup, so a crash during a write cannot
    /// destroy progress. ToJson and FromJson are public for cloud save.
    /// </summary>
    public sealed class SaveSystem
    {
        public const int CurrentVersion = 1;
        public const string FileName = "save.json";

        readonly string directory;
        public string FilePath { get { return Path.Combine(directory, FileName); } }
        string BackupPath { get { return FilePath + ".bak"; } }
        string TempPath { get { return FilePath + ".tmp"; } }

        public SaveData Data { get; private set; }
        public event Action<SaveData> Saved;

        public SaveSystem(string directory = null)
        {
            this.directory = string.IsNullOrEmpty(directory) ? Application.persistentDataPath : directory;
        }

        public SaveData Load()
        {
            // The temporary file is complete whenever it exists without a main file
            // (the app was closed between the two steps of Save).
            Data = TryRead(FilePath) ?? TryRead(TempPath) ?? TryRead(BackupPath) ?? CreateNew();
            return Data;
        }

        public static SaveData CreateNew()
        {
            return new SaveData
            {
                version = CurrentVersion,
                installId = Guid.NewGuid().ToString("N"),
                createdUtcTicks = DateTime.UtcNow.Ticks
            };
        }

        SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return FromJson(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSystem] Could not read " + path + ": " + e.Message);
                return null;
            }
        }

        public bool Save()
        {
            if (Data == null) return false;
            try
            {
                Data.version = CurrentVersion;
                Data.savedUtcTicks = DateTime.UtcNow.Ticks;
                Directory.CreateDirectory(directory);
                // 1. Write the new save next to the old one.
                File.WriteAllText(TempPath, ToJson(Data));
                if (File.Exists(FilePath))
                {
                    // 2. Keep the current file as the backup, but only if it is readable:
                    //    a damaged file must never replace a good backup.
                    if (TryRead(FilePath) != null) File.Copy(FilePath, BackupPath, true);
                    File.Delete(FilePath);
                }
                // 3. Put the new save in place. Until this line runs, Load finds the
                //    complete temporary file.
                File.Move(TempPath, FilePath);
                if (Saved != null) Saved(Data);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveSystem] Save failed: " + e.Message);
                return false;
            }
        }

        public void Replace(SaveData data) { Data = data ?? CreateNew(); }

        public void DeleteAll()
        {
            foreach (var p in new[] { FilePath, BackupPath, TempPath })
                if (File.Exists(p)) File.Delete(p);
        }

        public static string ToJson(SaveData data) { return JsonUtility.ToJson(data); }

        [Serializable] class VersionProbe { public int version; }

        /// <summary>Parses a save and upgrades it step by step to the current version. Returns null for unusable text.</summary>
        public static SaveData FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var probe = JsonUtility.FromJson<VersionProbe>(json);
            if (probe == null) return null;
            if (probe.version > CurrentVersion)
            {
                // Written by a newer build: read what we understand and keep going.
                Debug.LogWarning("[SaveSystem] Save version " + probe.version + " is newer than this build.");
            }
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null) return null;
            int version = probe.version;
            while (version < CurrentVersion)
            {
                Migrate(data, version);
                version++;
            }
            data.version = Math.Max(version, CurrentVersion);
            Repair(data);
            return data;
        }

        /// <summary>One upgrade step, from the given version to the next.</summary>
        static void Migrate(SaveData data, int fromVersion)
        {
            switch (fromVersion)
            {
                case 0:
                    // Version 0 files (early prototypes) had no install id or creation time.
                    if (string.IsNullOrEmpty(data.installId)) data.installId = Guid.NewGuid().ToString("N");
                    if (data.createdUtcTicks == 0) data.createdUtcTicks = DateTime.UtcNow.Ticks;
                    break;
            }
        }

        static void Repair(SaveData d)
        {
            if (string.IsNullOrEmpty(d.installId)) d.installId = Guid.NewGuid().ToString("N");
            if (d.levelStars == null) d.levelStars = new System.Collections.Generic.List<int>();
            if (d.unlockedSoaps == null) d.unlockedSoaps = new System.Collections.Generic.List<string>();
            if (d.tools == null) d.tools = new System.Collections.Generic.List<ToolProgress>();
            if (d.prizes == null) d.prizes = new System.Collections.Generic.List<PrizeCount>();
            if (d.settings == null) d.settings = new SettingsData();
            if (d.privacy == null) d.privacy = new PrivacyData();
            if (d.selectedTool == null) d.selectedTool = "";
            d.nextLevel = Math.Max(1, d.nextLevel);
            d.coins = Math.Max(0, d.coins);
            d.gems = Math.Max(0, d.gems);
            d.keys = Math.Max(0, d.keys);
        }
    }
}
