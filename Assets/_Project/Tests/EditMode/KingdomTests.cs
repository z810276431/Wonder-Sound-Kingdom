using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed class KingdomTests
    {
        public static IEnumerable Scenarios()
        { foreach (var pair in CoreScenarios.All()) yield return new TestCaseData(pair.Value).SetName(pair.Key); }
        [TestCaseSource(nameof(Scenarios))]
        public void CoreRules(Action scenario) { scenario(); }
        [Test]
        public void AllNewRegionsFinishRestoreAndKeepIndependentRewards()
        {
            var content = Resources.Load<GameContent>("GameContent");
            Assert.That(content.regions.Length, Is.EqualTo(3));
            foreach (var region in content.regions) { region.Validate(); foreach (var level in region.levels) RegionScenarios.Complete(level); }
            RegionScenarios.InterruptedAndCorruptStates(content.regions);
            RegionScenarios.RewardAndRegionIsolation(content.regions);
        }
        [Test]
        public void StoryWorkshopBuildsAllConfiguredCombinations()
        {
            var content = Resources.Load<GameContent>("GameContent");
            Assert.That(content.storyWorkshop, Is.Not.Null);
            StoryWorkshopScenarios.Combinations(content.storyWorkshop);
        }
        [Test]
        public void EveryConfiguredForestTileHasAPathToItsTreasure()
        {
            var content = Resources.Load<GameContent>("GameContent"); Assert.That(content, Is.Not.Null);
            Assert.That(content.forestLevels.Length, Is.EqualTo(5));
            foreach (var level in content.forestLevels)
            {
                level.Validate();
                for (int y = 0; y < level.height; y++) for (int x = 0; x < level.width; x++)
                {
                    var point = new GridPoint(x, y);
                    if (level.IsWalkable(point)) Assert.That(PathFinder.Find(level, point, level.treasure), Is.Not.Null, level.id + " has a stranded tile.");
                }
            }
        }
        [Test]
        public void AllCatalogSpeechHasRecordedAudio()
        {
            var data = Resources.Load<TextAsset>("VoiceCatalog"); Assert.That(data, Is.Not.Null);
            foreach (VoiceEntry entry in JsonUtility.FromJson<VoiceCatalog>(data.text).entries)
                Assert.That(Resources.Load<AudioClip>("Voice/" + entry.id), Is.Not.Null, entry.id);
        }
        [Test]
        public void EveryNaturalVoiceContainsEveryNarrationClip()
        {
            var catalog = JsonUtility.FromJson<VoiceCatalog>(Resources.Load<TextAsset>("VoiceCatalog").text);
            foreach (string id in new[] { "xiaoxiao", "xiaoyi", "yunxi" })
                foreach (VoiceEntry entry in catalog.entries)
                {
                    AudioClip clip = Resources.Load<AudioClip>("VoicePacks/" + id + "/" + entry.id);
                    Assert.That(clip, Is.Not.Null, id + "/" + entry.id);
                    Assert.That(clip.length, Is.GreaterThan(0), id + "/" + entry.id);
                }
        }
        [Test]
        public void LegacySavesKeepRewardsWhenStoryAndVoiceFieldsAreAbsent()
        {
            var progress = JsonUtility.FromJson<PlayerSaveData>("{\"schemaVersion\":1,\"stars\":6,\"completed\":[\"forest-1\",\"animal\"],\"activeGame\":\"concert\",\"concertRound\":1}");
            progress.Normalize();
            Assert.That(progress.stars, Is.EqualTo(6)); Assert.That(progress.concertRound, Is.EqualTo(1));
            Assert.That(progress.storyCompleted, Is.False);
            var settings = JsonUtility.FromJson<AccessibilitySettings>("{\"schemaVersion\":1,\"voiceVolume\":0.8,\"musicVolume\":0}");
            settings.Normalize(); Assert.That(settings.voiceId, Is.EqualTo("xiaoxiao")); Assert.That(settings.musicVolume, Is.Zero);
        }
        [Test]
        public void ReleaseParserRejectsPrereleasesAndMalformedData()
        {
            string valid = UpdateFixtures.Release("v0.4.4");
            Assert.That(UpdateService.Parse(valid, "0.4.3").status, Is.EqualTo(UpdateStatus.Available));
            Assert.That(UpdateService.Parse(valid, "0.4.4").status, Is.EqualTo(UpdateStatus.Current));
            Assert.That(UpdateService.Parse(valid.Replace("\"prerelease\":false", "\"prerelease\":true"), "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
            Assert.That(UpdateService.Parse("not json", "0.4.3").status, Is.EqualTo(UpdateStatus.Invalid));
        }
        [Test]
        public void SaveServiceRoundTripsRealJsonAndSettings()
        {
            string directory = System.IO.Path.Combine(Application.temporaryCachePath, "wonder-sound-json-" + Guid.NewGuid().ToString("N"));
            try
            {
                var first = new SaveService(directory); first.Progress.Award("forest-1"); first.Progress.activeGame = "forest"; first.Progress.playerX = 2;
                first.Settings.musicVolume = 0; first.Settings.soundMode = SoundMode.Mono;
                first.Progress.storyCompleted = true; first.Settings.voiceId = "xiaoyi";
                Assert.That(first.SaveProgress() && first.SaveSettings(), Is.True);
                var loaded = new SaveService(directory);
                Assert.That(loaded.Progress.stars, Is.EqualTo(3)); Assert.That(loaded.Progress.playerX, Is.EqualTo(2));
                Assert.That(loaded.Progress.storyCompleted, Is.True); Assert.That(loaded.Settings.voiceId, Is.EqualTo("xiaoyi"));
                Assert.That(loaded.Settings.musicVolume, Is.Zero); Assert.That(loaded.Settings.soundMode, Is.EqualTo(SoundMode.Mono));
            }
            finally
            {
                string resolved = System.IO.Path.GetFullPath(directory);
                string expected = System.IO.Path.GetFullPath(Application.temporaryCachePath).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar + "wonder-sound-json-";
                Assert.That(resolved.StartsWith(expected, StringComparison.OrdinalIgnoreCase), Is.True);
                if (System.IO.Directory.Exists(resolved)) System.IO.Directory.Delete(resolved, true);
            }
        }
    }
}
