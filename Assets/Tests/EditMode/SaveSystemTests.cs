using System.IO;
using NUnit.Framework;

namespace SoapStudio.Tests
{
    public class SaveSystemTests
    {
        string dir;

        [SetUp]
        public void MakeFolder()
        {
            dir = Path.Combine(Path.GetTempPath(), "soap_save_tests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void RemoveFolder() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        static void Fill(SaveData d)
        {
            d.coins = 1234; d.gems = 7; d.keys = 2;
            d.nextLevel = 9;
            d.SetStars(1, 3); d.SetStars(2, 2); d.SetStars(8, 1);
            d.unlockedSoaps.Add("classic_white");
            d.unlockedSoaps.Add("honeycomb");
            d.tools.Add(new ToolProgress { id = "chef_knife", level = 3 });
            d.selectedTool = "chef_knife";
            d.AddPrize("duck"); d.AddPrize("duck"); d.AddPrize("donut");
            d.settings.cutVolume = 0.25f;
            d.settings.leftHanded = true;
            d.settings.hapticStrength = 0.4f;
            d.privacy.ageAnswered = true;
            d.privacy.consentRequired = true;
            d.privacy.consentAnswered = true;
            d.privacy.analyticsConsent = true;
        }

        [Test]
        public void RoundTripKeepsEveryValue()
        {
            var first = new SaveSystem(dir);
            SaveData data = first.Load();
            string installId = data.installId;
            Fill(data);
            Assert.IsTrue(first.Save());

            SaveData loaded = new SaveSystem(dir).Load();
            Assert.AreEqual(SaveSystem.CurrentVersion, loaded.version);
            Assert.AreEqual(installId, loaded.installId);
            Assert.AreEqual(1234, loaded.coins);
            Assert.AreEqual(7, loaded.gems);
            Assert.AreEqual(2, loaded.keys);
            Assert.AreEqual(9, loaded.nextLevel);
            Assert.AreEqual(3, loaded.StarsFor(1));
            Assert.AreEqual(2, loaded.StarsFor(2));
            Assert.AreEqual(0, loaded.StarsFor(5));
            Assert.AreEqual(1, loaded.StarsFor(8));
            CollectionAssert.AreEqual(new[] { "classic_white", "honeycomb" }, loaded.unlockedSoaps);
            Assert.AreEqual(3, loaded.Tool("chef_knife").level);
            Assert.AreEqual("chef_knife", loaded.selectedTool);
            Assert.AreEqual(2, loaded.PrizeOwned("duck"));
            Assert.AreEqual(1, loaded.PrizeOwned("donut"));
            Assert.AreEqual(0.25f, loaded.settings.cutVolume, 1e-5f);
            Assert.IsTrue(loaded.settings.leftHanded);
            Assert.AreEqual(0.4f, loaded.settings.hapticStrength, 1e-5f);
            Assert.IsTrue(loaded.privacy.ageAnswered);
            Assert.IsTrue(loaded.privacy.analyticsConsent);
            Assert.IsFalse(loaded.privacy.personalizedAds);
        }

        [Test]
        public void JsonRoundTripMatches()
        {
            SaveData data = SaveSystem.CreateNew();
            Fill(data);
            string json = SaveSystem.ToJson(data);
            Assert.AreEqual(json, SaveSystem.ToJson(SaveSystem.FromJson(json)));
        }

        [Test]
        public void FirstLoadCreatesAFreshSave()
        {
            SaveData data = new SaveSystem(dir).Load();
            Assert.AreEqual(1, data.nextLevel);
            Assert.AreEqual(0, data.coins);
            Assert.IsNotEmpty(data.installId);
            Assert.IsFalse(data.privacy.ageAnswered);
        }

        [Test]
        public void CorruptFileFallsBackToTheBackup()
        {
            var system = new SaveSystem(dir);
            system.Load().coins = 50;
            system.Save();
            system.Data.coins = 80;
            system.Save(); // the 50 coin file is now the backup
            File.WriteAllText(system.FilePath, "{ this is not json");

            SaveData loaded = new SaveSystem(dir).Load();
            Assert.AreEqual(50, loaded.coins);
        }

        [Test]
        public void InterruptedSaveIsRecoveredFromTheTemporaryFile()
        {
            var system = new SaveSystem(dir);
            system.Load().coins = 10;
            system.Save();
            // Closed between "delete the old file" and "move the new one in place".
            SaveData newer = SaveSystem.CreateNew();
            newer.coins = 99;
            File.WriteAllText(system.FilePath + ".tmp", SaveSystem.ToJson(newer));
            File.Delete(system.FilePath);

            Assert.AreEqual(99, new SaveSystem(dir).Load().coins);
        }

        [Test]
        public void ADamagedFileNeverReplacesAGoodBackup()
        {
            var system = new SaveSystem(dir);
            system.Load().coins = 50;
            system.Save();
            system.Data.coins = 60;
            system.Save(); // backup holds 50, main holds 60
            File.WriteAllText(system.FilePath, "garbage");

            var again = new SaveSystem(dir);
            Assert.AreEqual(50, again.Load().coins); // loaded from the backup
            again.Data.coins = 70;
            again.Save(); // must not copy the damaged file over the backup
            File.WriteAllText(again.FilePath, "garbage");
            Assert.AreEqual(50, new SaveSystem(dir).Load().coins);
        }

        [Test]
        public void OldVersionIsMigratedToTheCurrentOne()
        {
            // A version 0 file: no version field, no install id.
            SaveData loaded = SaveSystem.FromJson("{\"coins\":15,\"nextLevel\":4}");
            Assert.AreEqual(SaveSystem.CurrentVersion, loaded.version);
            Assert.AreEqual(15, loaded.coins);
            Assert.AreEqual(4, loaded.nextLevel);
            Assert.IsNotEmpty(loaded.installId);
            Assert.IsNotNull(loaded.settings);
            Assert.IsNotNull(loaded.privacy);
        }

        [Test]
        public void BadValuesAreRepaired()
        {
            SaveData loaded = SaveSystem.FromJson("{\"version\":1,\"coins\":-5,\"nextLevel\":0}");
            Assert.AreEqual(0, loaded.coins);
            Assert.AreEqual(1, loaded.nextLevel);
        }

        [Test]
        public void EmptyTextIsRejected()
        {
            Assert.IsNull(SaveSystem.FromJson(""));
            Assert.IsNull(SaveSystem.FromJson(null));
        }

        [Test]
        public void StarsNeverGoDown()
        {
            var d = new SaveData();
            d.SetStars(3, 3);
            d.SetStars(3, 1);
            Assert.AreEqual(3, d.StarsFor(3));
        }
    }
}
