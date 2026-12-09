using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    public struct LevelReward
    {
        public int baseCoins, starCoins, perfectCoins, cutCoins, total;
        public float multiplier;
    }

    /// <summary>Coins, tools and prizes. Every number comes from balance.json and tools.json.</summary>
    public sealed class Economy
    {
        readonly GameDatabase db;
        readonly SaveData save;
        Rng rng;

        public event Action<int> CoinsChanged;

        public Economy(GameDatabase db, SaveData save, uint seed = 0)
        {
            this.db = db;
            this.save = save;
            rng = new Rng(seed != 0 ? seed : (uint)DateTime.UtcNow.Ticks);
        }

        public int Coins { get { return save.coins; } }

        /// <summary>Makes sure a fresh save owns the starting tool and has starting coins.</summary>
        public void EnsureDefaults()
        {
            if (save.tools.Count == 0 && db.Tools.Count > 0)
            {
                ToolDef first = db.Tools[0];
                foreach (var t in db.Tools) if (t.unlockLevel <= 1 && t.price == 0) { first = t; break; }
                save.tools.Add(new ToolProgress { id = first.id, level = 0 });
                save.selectedTool = first.id;
                save.coins += db.Balance.economy.startingCoins;
            }
            if (db.Tool(save.selectedTool) == null || save.Tool(save.selectedTool) == null)
                save.selectedTool = save.tools.Count > 0 ? save.tools[0].id : "";
        }

        public void AddCoins(int amount)
        {
            if (amount == 0) return;
            save.coins = Mathf.Max(0, save.coins + amount);
            if (CoinsChanged != null) CoinsChanged(save.coins);
        }

        public bool Spend(int amount)
        {
            if (amount < 0 || save.coins < amount) return false;
            save.coins -= amount;
            if (CoinsChanged != null) CoinsChanged(save.coins);
            return true;
        }

        // ---- tools ------------------------------------------------------------

        public bool IsToolOwned(string id) { return save.Tool(id) != null; }
        public bool IsToolAvailable(ToolDef def) { return def != null && save.nextLevel >= def.unlockLevel; }
        public int ToolLevel(string id) { var t = save.Tool(id); return t != null ? t.level : 0; }

        public ToolDef SelectedTool
        {
            get { return db.Tool(save.selectedTool) ?? (db.Tools.Count > 0 ? db.Tools[0] : null); }
        }

        public bool SelectTool(string id)
        {
            if (!IsToolOwned(id) || db.Tool(id) == null) return false;
            save.selectedTool = id;
            return true;
        }

        public bool BuyTool(string id)
        {
            ToolDef def = db.Tool(id);
            if (def == null || IsToolOwned(id) || !IsToolAvailable(def)) return false;
            if (!Spend(def.price)) return false;
            save.tools.Add(new ToolProgress { id = id, level = 0 });
            AnalyticsEvents.ToolUnlocked(id, def.price);
            return true;
        }

        /// <summary>Cost of the next upgrade, or -1 at the top level.</summary>
        public int UpgradeCost(ToolDef def)
        {
            if (def == null || def.levels == null) return -1;
            int next = ToolLevel(def.id) + 1;
            return next < def.levels.Length ? def.levels[next].cost : -1;
        }

        public bool UpgradeTool(string id)
        {
            ToolDef def = db.Tool(id);
            ToolProgress progress = save.Tool(id);
            if (def == null || progress == null) return false;
            int cost = UpgradeCost(def);
            if (cost < 0 || !Spend(cost)) return false;
            progress.level++;
            AnalyticsEvents.ToolUpgraded(id, progress.level + 1, cost);
            return true;
        }

        // ---- soaps and prizes ---------------------------------------------------

        public bool UnlockSoapIfNew(string soapId, int levelNumber)
        {
            if (string.IsNullOrEmpty(soapId) || save.unlockedSoaps.Contains(soapId)) return false;
            save.unlockedSoaps.Add(soapId);
            AnalyticsEvents.SoapUnlocked(soapId, levelNumber);
            return true;
        }

        /// <summary>Picks the figure hidden in a level's soap.</summary>
        public PrizeDef RollPrize(LevelDef level)
        {
            if (level.prize != "auto")
            {
                PrizeDef fixedPrize = db.Prize(level.prize);
                if (fixedPrize != null) return fixedPrize;
            }
            var eco = db.Balance.economy;
            int rarity;
            if (level.IsGiant) rarity = eco.giantPrizeRarity;
            else
            {
                rarity = RollRarity(eco.prizeRarityWeights);
                if (level.IsGolden) rarity = Mathf.Max(rarity, eco.goldenPrizeMinRarity);
            }
            // Walk down to a rarity that has figures, so thin data never breaks a level.
            for (int r = Mathf.Clamp(rarity, 0, 3); r >= 0; r--)
            {
                List<PrizeDef> pool = db.Prizes.FindAll(p => p.rarity == r);
                if (pool.Count > 0) return pool[rng.Range(0, pool.Count)];
            }
            return db.Prizes.Count > 0 ? db.Prizes[rng.Range(0, db.Prizes.Count)] : null;
        }

        int RollRarity(int[] weights)
        {
            if (weights == null || weights.Length == 0) return 0;
            int total = 0;
            foreach (int w in weights) total += Mathf.Max(0, w);
            if (total <= 0) return 0;
            int roll = rng.Range(0, total);
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= Mathf.Max(0, weights[i]);
                if (roll < 0) return i;
            }
            return 0;
        }

        /// <summary>Adds the figure to the collection. A duplicate turns into coins; returns that amount.</summary>
        public int AwardPrize(PrizeDef prize, int levelNumber, out bool duplicate)
        {
            duplicate = false;
            if (prize == null) return 0;
            duplicate = save.PrizeOwned(prize.id) > 0;
            save.AddPrize(prize.id);
            AnalyticsEvents.PrizeFound(prize.id, prize.rarity, duplicate, levelNumber);
            if (!duplicate) return 0;
            int[] table = db.Balance.economy.duplicateCoins;
            int coins = table != null && table.Length > 0 ? table[Mathf.Clamp(prize.rarity, 0, table.Length - 1)] : 0;
            AddCoins(coins);
            return coins;
        }

        public LevelReward ComputeReward(int levelNumber, LevelDef level, int stars, int perfectLayers, int cutCoins)
        {
            var eco = db.Balance.economy;
            var r = new LevelReward();
            r.baseCoins = eco.levelBaseCoins + eco.levelCoinsPerLevel * Mathf.Max(0, levelNumber - 1);
            int[] starTable = eco.starBonusCoins;
            r.starCoins = starTable != null && starTable.Length > 0 ? starTable[Mathf.Clamp(stars, 0, starTable.Length - 1)] : 0;
            r.perfectCoins = perfectLayers * eco.perfectLayerCoins;
            r.cutCoins = Mathf.Max(0, cutCoins);
            r.multiplier = level.IsGolden ? eco.goldenMultiplier : (level.IsGiant ? eco.giantMultiplier : 1f);
            r.total = Mathf.RoundToInt((r.baseCoins + r.starCoins + r.perfectCoins + r.cutCoins) * r.multiplier);
            return r;
        }
    }
}
