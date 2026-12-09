using System.Collections.Generic;
using NUnit.Framework;

namespace SoapStudio.Tests
{
    public class GameDatabaseTests
    {
        GameDatabase db;

        [OneTimeSetUp]
        public void Load() { db = GameDatabase.LoadFromResources(); }

        [Test]
        public void DataFilesLoadAndCrossReferencesAreValid()
        {
            List<string> errors = db.Validate();
            Assert.IsEmpty(errors, string.Join("\n", errors.ToArray()));
        }

        [Test]
        public void PhaseOneContentCountsAreRight()
        {
            Assert.AreEqual(5, db.Soaps.Count, "soaps");
            Assert.AreEqual(3, db.Tools.Count, "tools");
            Assert.AreEqual(20, db.Levels.Count, "levels");
            Assert.GreaterOrEqual(db.Prizes.Count, 16, "prizes");
            Assert.AreEqual(4, db.Sounds.families.Length, "sound families");
        }

        [Test]
        public void EveryToolHasFiveUpgradeLevelsThatGetBetter()
        {
            foreach (ToolDef tool in db.Tools)
            {
                Assert.AreEqual(5, tool.levels.Length, tool.id);
                for (int i = 1; i < tool.levels.Length; i++)
                {
                    Assert.Greater(tool.levels[i].width, tool.levels[i - 1].width, tool.id + " width");
                    Assert.Greater(tool.levels[i].sharpness, tool.levels[i - 1].sharpness, tool.id + " sharpness");
                    Assert.GreaterOrEqual(tool.levels[i].cost, tool.levels[i - 1].cost, tool.id + " cost");
                }
            }
        }

        [Test]
        public void LevelsFollowTheGoldenAndGiantRhythm()
        {
            foreach (LevelDef level in db.Levels)
            {
                if (level.id % 10 == 0) Assert.AreEqual("giant", level.twist, "level " + level.id);
                else if (level.id % 5 == 0) Assert.AreEqual("golden", level.twist, "level " + level.id);
                else Assert.AreEqual("none", level.twist, "level " + level.id);
            }
        }

        [Test]
        public void LevelIdsRunFromOneWithNoGaps()
        {
            for (int i = 0; i < db.Levels.Count; i++) Assert.AreEqual(i + 1, db.Levels[i].id);
        }

        [Test]
        public void LevelsPastTheTableRepeat()
        {
            Assert.AreSame(db.Levels[0], db.LevelForNumber(1));
            Assert.AreSame(db.Levels[0], db.LevelForNumber(db.Levels.Count + 1));
            Assert.AreSame(db.Levels[db.Levels.Count - 1], db.LevelForNumber(db.Levels.Count));
        }

        [Test]
        public void FirstToolIsFreeAndAvailableFromLevelOne()
        {
            Assert.AreEqual(0, db.Tools[0].price);
            Assert.LessOrEqual(db.Tools[0].unlockLevel, 1);
        }

        [Test]
        public void TextLookupFormatsArgumentsAndFallsBackToTheKey()
        {
            Assert.AreEqual("Level 7", db.Text("hud.level", 7));
            Assert.AreEqual("no.such.key", db.Text("no.such.key"));
        }

        [Test]
        public void CsvReaderHandlesQuotesAndBlankLines()
        {
            var rows = CsvReader.Parse("id,note\r\n1,\"hello, \"\"soap\"\"\"\n\n2,plain\n");
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("hello, \"soap\"", rows[0]["note"]);
            Assert.AreEqual("2", rows[1]["id"]);
        }

        [Test]
        public void ValidationReportsABrokenReference()
        {
            var broken = GameDatabase.Load(name =>
            {
                if (name == "levels") return "id,world,soap,mode,goal,twist,prize,par\n1,spa_bathroom,no_such_soap,shave,2,none,auto,8\n";
                var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/" + name);
                return asset != null ? asset.text : null;
            });
            Assert.IsTrue(broken.Validate().Exists(e => e.Contains("no_such_soap")));
        }
    }
}
