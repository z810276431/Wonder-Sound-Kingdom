using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed class LearningTests
    {
        private GameContent Content { get { return Resources.Load<GameContent>("GameContent"); } }
        [Test] public void EveryAdvancedVariantCompletesAndRestores() { LearningScenarios.CompleteAll(Content.lessons, Content.lexicon); }
        [Test] public void WholeWordAndSyllableSpellingBothWork() { LearningScenarios.WholeWordSpelling(Content.lessons, Content.lexicon); }
        [Test] public void PinyinAndChineseEditingKeepTheirContracts() { LearningScenarios.PinyinAndEditing(Content.lessons, Content.lexicon); }
        [Test] public void LearningRecordsAndRewardsDoNotChangeOriginalEnding() { LearningScenarios.SavesRecordsAndRewards(Content.lessons, Content.lexicon); }
        [Test]
        public void VersionTwoProgressMigratesAndPreservesItsOriginalBackup()
        {
            InTemporaryDirectory(directory => {
                var old = new PlayerSaveData { schemaVersion = 2, storyCompleted = true, endingSeen = true, selectedPet = "owl", activeGame = "ocean", concertRound = 2, concertInProgress = true };
                foreach (string region in new[] { "forest", "ocean", "castle", "friendship" }) for (int i = 1; i <= 5; i++) old.Award(region + "-" + i);
                old.Award("animal"); old.Award("concert"); old.ocean.level = 0; old.ocean.checkpoint = new RegionCheckpoint { x = 1, y = 1 };
                string original = JsonUtility.ToJson(old, true), path = Path.Combine(directory, "save.json"); File.WriteAllText(path, original);
                var service = new SaveService(directory);
                Assert.That(service.Migrated, Is.True); Assert.That(service.Progress.schemaVersion, Is.EqualTo(3));
                Assert.That(service.Progress.stars, Is.EqualTo(66)); Assert.That(service.Progress.KingdomComplete, Is.True);
                Assert.That(service.Progress.endingSeen && service.Progress.storyCompleted && service.Progress.concertInProgress, Is.True);
                Assert.That(service.Progress.concertRound, Is.EqualTo(2)); Assert.That(service.Progress.ocean.checkpoint.x, Is.EqualTo(1));
                Assert.That(File.ReadAllText(path + ".v2.original"), Is.EqualTo(original));
                service.Progress.Award("advanced-forest-1"); service.SaveProgress();
                var next = new SaveService(directory); Assert.That(next.Migrated, Is.False); Assert.That(next.Progress.stars, Is.EqualTo(69));
                Assert.That(File.ReadAllText(path + ".v2.original"), Is.EqualTo(original));
            });
        }
        [Test]
        public void SavedChineseDraftAndCandidateCompositionSurviveReloadAndTierChanges()
        {
            InTemporaryDirectory(directory => {
                var save = new SaveService(directory); var lesson = Array.Find(Content.lessons, item => item.id == "advanced-friendship-2");
                var session = new LearningSession(lesson, Content.lexicon, new LearningCheckpoint { lessonId = lesson.id, typingTier = 2, set = 1 });
                foreach (char c in "qing") session.Insert(c); session.OpenCandidates(); session.CommitCandidate(0);
                session.Insert('n'); session.Insert('i'); session.OpenCandidates(); session.UseHint();
                save.Progress.learning.Add(session.State); save.Progress.activeGame = "learning"; save.Progress.activeLesson = lesson.id;
                save.Settings.typingTier = 0; Assert.That(save.SaveProgress() && save.SaveSettings(), Is.True);
                var loaded = new SaveService(directory);
                var restored = new LearningSession(lesson, Content.lexicon, loaded.Progress.LessonProgress(lesson.id));
                Assert.That(restored.State.draft, Is.EqualTo("请")); Assert.That(restored.State.buffer, Is.EqualTo("ni"));
                Assert.That(restored.State.candidates && restored.State.hinted, Is.True); Assert.That(restored.Tier, Is.EqualTo(2)); Assert.That(restored.State.set, Is.EqualTo(1));
                Assert.That(restored.Candidates()[0].text, Is.EqualTo("你"));
            });
        }
        [Test]
        public void FutureSaveStillCannotBeReplacedByLearningProgress()
        {
            InTemporaryDirectory(directory => {
                string path = Path.Combine(directory, "save.json"), future = "{\"schemaVersion\":4,\"completed\":[\"future-1\"]}"; File.WriteAllText(path, future);
                var save = new SaveService(directory); save.Progress.Award("advanced-forest-1");
                Assert.That(save.ProgressReadOnly, Is.True); Assert.That(save.SaveProgress(), Is.False); Assert.That(File.ReadAllText(path), Is.EqualTo(future));
            });
        }
        [Test]
        public void LearningContentMatchesSourceAndAllReferencesExist()
        {
            var fixture = ScriptableObject.CreateInstance<GameContent>();
            try
            {
                JsonUtility.FromJsonOverwrite(Resources.Load<TextAsset>("Content").text, fixture);
                var catalog = JsonUtility.FromJson<VoiceCatalog>(Resources.Load<TextAsset>("VoiceCatalog").text); var keys = new HashSet<string>();
                foreach (var entry in catalog.entries) keys.Add(entry.id);
                for (int i = 0; i < Content.lessons.Length; i++)
                {
                    Assert.That(JsonUtility.ToJson(Content.lessons[i]), Is.EqualTo(JsonUtility.ToJson(fixture.lessons[i])));
                    foreach (var round in Content.lessons[i].rounds) foreach (var question in round.variants)
                    {
                        foreach (string key in new[] { question.prompt, question.hint, question.feedback, question.model }) if (!string.IsNullOrEmpty(key)) Assert.That(keys, Contains.Item(key));
                        foreach (string key in question.examples) Assert.That(keys, Contains.Item(key));
                    }
                }
                Assert.That(Content.lexicon.Length, Is.EqualTo(60));
                foreach (var word in Content.lexicon) { Assert.That(keys, Contains.Item(word.speech)); Assert.That(keys, Contains.Item(word.pronunciation)); }
            }
            finally { UnityEngine.Object.DestroyImmediate(fixture); }
        }
        private static void InTemporaryDirectory(Action<string> test)
        {
            string path = Path.Combine(Application.temporaryCachePath, "wonder-learning-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(path);
            try { test(path); }
            finally
            {
                string resolved = Path.GetFullPath(path), prefix = Path.GetFullPath(Application.temporaryCachePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "wonder-learning-test-";
                Assert.That(resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase), Is.True); Directory.Delete(resolved, true);
            }
        }
    }
}
