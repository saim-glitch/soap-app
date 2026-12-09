using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// All game content, loaded from text files in Assets/Resources/Data.
    /// Nothing here is hard coded: edit the files to change the game.
    /// </summary>
    public sealed class GameDatabase
    {
        public BalanceDef Balance { get; private set; }
        public List<SoapDef> Soaps { get; private set; }
        public List<ToolDef> Tools { get; private set; }
        public List<LevelDef> Levels { get; private set; }
        public List<PrizeDef> Prizes { get; private set; }
        public List<PrizeSetDef> PrizeSets { get; private set; }
        public List<WorldDef> Worlds { get; private set; }
        public SoundSetFile Sounds { get; private set; }

        readonly Dictionary<string, SoapDef> soapById = new Dictionary<string, SoapDef>();
        readonly Dictionary<string, ToolDef> toolById = new Dictionary<string, ToolDef>();
        readonly Dictionary<string, PrizeDef> prizeById = new Dictionary<string, PrizeDef>();
        readonly Dictionary<string, WorldDef> worldById = new Dictionary<string, WorldDef>();
        readonly Dictionary<string, SoundFamilyDef> familyById = new Dictionary<string, SoundFamilyDef>();
        readonly Dictionary<string, string> strings = new Dictionary<string, string>();

        public static readonly string[] Modes = { "shave", "cube" };
        public static readonly string[] Twists = { "none", "golden", "giant" };

        /// <summary>Loads every data file from Resources/Data.</summary>
        public static GameDatabase LoadFromResources(string language = "en")
        {
            return Load(name =>
            {
                var asset = Resources.Load<TextAsset>("Data/" + name);
                return asset != null ? asset.text : null;
            }, language);
        }

        /// <summary>Loads from any text source. Used by tests and later by remote content.</summary>
        public static GameDatabase Load(Func<string, string> readText, string language = "en")
        {
            var db = new GameDatabase();
            db.Balance = FromJson<BalanceDef>(readText("balance")) ?? new BalanceDef();

            var soapFile = FromJson<SoapFile>(readText("soaps"));
            db.Soaps = new List<SoapDef>(soapFile != null && soapFile.soaps != null ? soapFile.soaps : new SoapDef[0]);
            foreach (var s in db.Soaps) if (!string.IsNullOrEmpty(s.id)) db.soapById[s.id] = s;

            var toolFile = FromJson<ToolFile>(readText("tools"));
            db.Tools = new List<ToolDef>(toolFile != null && toolFile.tools != null ? toolFile.tools : new ToolDef[0]);
            foreach (var t in db.Tools) if (!string.IsNullOrEmpty(t.id)) db.toolById[t.id] = t;

            var prizeFile = FromJson<PrizeFile>(readText("prizes"));
            db.Prizes = new List<PrizeDef>(prizeFile != null && prizeFile.prizes != null ? prizeFile.prizes : new PrizeDef[0]);
            db.PrizeSets = new List<PrizeSetDef>(prizeFile != null && prizeFile.sets != null ? prizeFile.sets : new PrizeSetDef[0]);
            foreach (var p in db.Prizes) if (!string.IsNullOrEmpty(p.id)) db.prizeById[p.id] = p;

            var worldFile = FromJson<WorldFile>(readText("worlds"));
            db.Worlds = new List<WorldDef>(worldFile != null && worldFile.worlds != null ? worldFile.worlds : new WorldDef[0]);
            foreach (var w in db.Worlds) if (!string.IsNullOrEmpty(w.id)) db.worldById[w.id] = w;

            db.Sounds = FromJson<SoundSetFile>(readText("soundsets")) ?? new SoundSetFile();
            if (db.Sounds.families == null) db.Sounds.families = new SoundFamilyDef[0];
            if (db.Sounds.global == null) db.Sounds.global = new string[0];
            foreach (var f in db.Sounds.families) if (!string.IsNullOrEmpty(f.id)) db.familyById[f.id] = f;

            db.Levels = ParseLevels(readText("levels"));

            var stringFile = FromJson<StringFile>(readText("strings_" + language)) ?? FromJson<StringFile>(readText("strings_en"));
            if (stringFile != null && stringFile.entries != null)
                foreach (var e in stringFile.entries) if (!string.IsNullOrEmpty(e.k)) db.strings[e.k] = e.v;
            return db;
        }

        static T FromJson<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (Exception e) { Debug.LogError("[GameDatabase] Could not parse " + typeof(T).Name + ": " + e.Message); return null; }
        }

        public static List<LevelDef> ParseLevels(string csv)
        {
            var list = new List<LevelDef>();
            foreach (var row in CsvReader.Parse(csv))
            {
                list.Add(new LevelDef
                {
                    id = CsvReader.Int(row, "id"),
                    world = CsvReader.Str(row, "world", "spa_bathroom"),
                    soap = CsvReader.Str(row, "soap"),
                    mode = CsvReader.Str(row, "mode", "shave"),
                    goal = Mathf.Max(1, CsvReader.Int(row, "goal", 3)),
                    twist = CsvReader.Str(row, "twist", "none"),
                    prize = CsvReader.Str(row, "prize", "auto"),
                    par = Mathf.Max(1, CsvReader.Int(row, "par", 12)),
                    note = CsvReader.Str(row, "note")
                });
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list;
        }

        public SoapDef Soap(string id) { SoapDef s; return id != null && soapById.TryGetValue(id, out s) ? s : null; }
        public ToolDef Tool(string id) { ToolDef t; return id != null && toolById.TryGetValue(id, out t) ? t : null; }
        public PrizeDef Prize(string id) { PrizeDef p; return id != null && prizeById.TryGetValue(id, out p) ? p : null; }
        public WorldDef World(string id) { WorldDef w; return id != null && worldById.TryGetValue(id, out w) ? w : null; }
        public SoundFamilyDef Family(string id) { SoundFamilyDef f; return id != null && familyById.TryGetValue(id, out f) ? f : null; }

        /// <summary>
        /// Level for a 1-based level number. Past the end of the table the levels
        /// repeat, so the player is never stuck while more content is being made.
        /// </summary>
        public LevelDef LevelForNumber(int number)
        {
            if (Levels == null || Levels.Count == 0) return null;
            int index = ((Mathf.Max(1, number) - 1) % Levels.Count);
            return Levels[index];
        }

        public string Text(string key)
        {
            string v;
            return key != null && strings.TryGetValue(key, out v) ? v : key;
        }

        public string Text(string key, params object[] args)
        {
            try { return string.Format(Text(key), args); }
            catch (FormatException) { return Text(key); }
        }

        /// <summary>Checks references between files. Returns a list of problems (empty when the data is sound).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (Soaps.Count == 0) errors.Add("No soaps loaded.");
            if (Tools.Count == 0) errors.Add("No tools loaded.");
            if (Levels.Count == 0) errors.Add("No levels loaded.");
            if (Prizes.Count == 0) errors.Add("No prizes loaded.");
            if (Worlds.Count == 0) errors.Add("No worlds loaded.");

            foreach (var s in Soaps)
            {
                if (s.layerColors == null || s.layerColors.Length == 0) errors.Add("Soap " + s.id + " has no layer colours.");
                else if (s.layerColors.Length > 5) errors.Add("Soap " + s.id + " has more than five layer colours.");
                if (Family(s.family) == null) errors.Add("Soap " + s.id + " uses unknown sound family " + s.family + ".");
            }
            foreach (var t in Tools)
            {
                if (t.levels == null || t.levels.Length != 5) errors.Add("Tool " + t.id + " must have exactly five upgrade levels.");
                if (t.blades < 1) errors.Add("Tool " + t.id + " needs at least one blade.");
            }
            var seen = new HashSet<int>();
            foreach (var l in Levels)
            {
                if (!seen.Add(l.id)) errors.Add("Duplicate level id " + l.id + ".");
                if (Soap(l.soap) == null) errors.Add("Level " + l.id + " uses unknown soap " + l.soap + ".");
                if (World(l.world) == null) errors.Add("Level " + l.id + " uses unknown world " + l.world + ".");
                if (Array.IndexOf(Modes, l.mode) < 0) errors.Add("Level " + l.id + " uses unknown mode " + l.mode + ".");
                if (Array.IndexOf(Twists, l.twist) < 0) errors.Add("Level " + l.id + " uses unknown twist " + l.twist + ".");
                if (l.prize != "auto" && Prize(l.prize) == null) errors.Add("Level " + l.id + " uses unknown prize " + l.prize + ".");
            }
            foreach (var p in Prizes)
            {
                if (p.parts == null || p.parts.Length == 0) errors.Add("Prize " + p.id + " has no parts.");
                if (PrizeSets.Find(x => x.id == p.set) == null) errors.Add("Prize " + p.id + " is in unknown set " + p.set + ".");
                if (p.rarity < 0 || p.rarity > 3) errors.Add("Prize " + p.id + " has an invalid rarity.");
            }
            foreach (var f in Sounds.families)
            {
                if (string.IsNullOrEmpty(f.scrape)) errors.Add("Sound family " + f.id + " has no scrape loop.");
                if (f.snaps == null || f.snaps.Length < 2) errors.Add("Sound family " + f.id + " needs at least two snap sounds.");
                if (f.drops == null || f.drops.Length < 2) errors.Add("Sound family " + f.id + " needs at least two drop sounds.");
                if (f.slides == null || f.slides.Length < 2) errors.Add("Sound family " + f.id + " needs at least two slide sounds.");
            }
            return errors;
        }
    }
}
