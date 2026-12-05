using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed class RegionSaveTests
    {
        private string directory;
        [SetUp] public void SetUp() { directory = Path.Combine(Application.temporaryCachePath, "wonder-region-save-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory); }
        [TearDown] public void TearDown()
        {
            string resolved = Path.GetFullPath(directory);
            Assert.That(resolved.StartsWith(Path.GetFullPath(Application.temporaryCachePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "wonder-region-save-", StringComparison.OrdinalIgnoreCase), Is.True);
            Directory.Delete(resolved, true);
        }
        [Test]
        public void LegacySaveIsBackedUpBeforeUpgradingAndOnlyOnce()
        {
            string path = Path.Combine(directory, "save.json");
            string legacy = "{\"schemaVersion\":1,\"completed\":[\"forest-1\",\"forest-2\",\"animal\"],\"stars\":9,\"selectedPet\":\"owl\",\"activeGame\":\"concert\",\"concertRound\":1,\"storyCompleted\":true}";
            File.WriteAllText(path, legacy);
            var save = new SaveService(directory);
            Assert.That(save.Migrated, Is.True); Assert.That(save.Progress.schemaVersion, Is.EqualTo(3));
            Assert.That(File.ReadAllText(path + ".v1.original"), Is.EqualTo(legacy));
            Assert.That(save.Progress.stars, Is.EqualTo(9)); Assert.That(save.Progress.selectedPet, Is.EqualTo("owl"));
            Assert.That(save.Progress.storyCompleted, Is.True); Assert.That(save.Progress.concertRound, Is.EqualTo(1));
            Assert.That(save.Progress.activeGame, Is.EqualTo("concert")); Assert.That(save.Progress.concertInProgress, Is.True);
            save.Progress.Award("ocean-1"); save.SaveProgress();
            var again = new SaveService(directory);
            Assert.That(again.Migrated, Is.False); Assert.That(again.Progress.stars, Is.EqualTo(12));
            Assert.That(File.ReadAllText(path + ".v1.original"), Is.EqualTo(legacy));
        }
        [Test]
        public void CorruptPrimaryUsesAndPreservesLegacyBackup()
        {
            string path = Path.Combine(directory, "save.json"); File.WriteAllText(path, "broken");
            string backup = "{\"schemaVersion\":1,\"completed\":[\"forest-1\"]}";
            File.WriteAllText(path + ".bak", backup);
            var save = new SaveService(directory);
            Assert.That(save.Recovered && save.Migrated, Is.True);
            Assert.That(save.Progress.stars, Is.EqualTo(3));
            Assert.That(File.ReadAllText(path + ".bak.v1.original"), Is.EqualTo(backup));
        }
        [Test]
        public void FutureProgressNeverGetsOverwrittenByAnOlderReader()
        {
            string path = Path.Combine(directory, "save.json");
            string future = "{\"schemaVersion\":99,\"completed\":[\"future-1\"]}";
            File.WriteAllText(path, future);
            var save = new SaveService(directory); Assert.That(save.ProgressReadOnly, Is.True);
            save.Progress.Award("forest-1"); Assert.That(save.SaveProgress(), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(future));
            Assert.That(File.Exists(path + ".bak"), Is.False);
        }
        [Test]
        public void RegionalCheckpointsRoundTripWithoutChangingVillageProgress()
        {
            var save = new SaveService(directory);
            save.Progress.concertRound = 2; save.Progress.animalRound = 1;
            save.Progress.ocean.level = 0; save.Progress.ocean.checkpoint = new RegionCheckpoint { x = 1, y = 2 };
            save.Progress.castle.level = 0; save.Progress.castle.checkpoint = new RegionCheckpoint { stage = 1, matched = new System.Collections.Generic.List<int> { 0,2 } };
            save.Progress.friendship.level = 0; save.Progress.friendship.checkpoint = new RegionCheckpoint { branch = 2 };
            Assert.That(save.SaveProgress(), Is.True);
            var loaded = new SaveService(directory);
            Assert.That(loaded.Progress.ocean.checkpoint.x, Is.EqualTo(1));
            Assert.That(loaded.Progress.castle.checkpoint.matched, Is.EquivalentTo(new[] {0,2}));
            Assert.That(loaded.Progress.friendship.checkpoint.branch, Is.EqualTo(2));
            Assert.That(loaded.Progress.concertRound, Is.EqualTo(2)); Assert.That(loaded.Progress.animalRound, Is.EqualTo(1));
        }
        [Test]
        public void SerializedRegionalContentMatchesTheStandaloneFixture()
        {
            var expected = ScriptableObject.CreateInstance<GameContent>();
            try
            {
                JsonUtility.FromJsonOverwrite(Resources.Load<TextAsset>("Content").text, expected);
                var actual = Resources.Load<GameContent>("GameContent");
                foreach (var region in expected.regions)
                {
                    var loaded = Array.Find(actual.regions, item => item.id == region.id);
                    // Unity serializes unused inline map objects as defaults rather than null.
                    for (int i = 0; i < region.levels.Length; i++) if (region.levels[i].task != RegionTask.Map) { region.levels[i].map = loaded.levels[i].map; }
                    Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(JsonUtility.ToJson(region)), region.id);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(expected); }
        }
    }
}
