using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed partial class NavigationTests
    {
        private IEnumerator TypeLearning(string text)
        {
            foreach (char c in text)
            {
                Key key;
                if (c == ' ') key = Key.Space;
                else key = (Key)Enum.Parse(typeof(Key), c >= '0' && c <= '9' ? "Digit" + c : char.ToUpperInvariant(c).ToString());
                yield return Press(key);
            }
        }
        private IEnumerator SelectLearning(string key)
        {
            if (FlowField<KingdomScreen>("screen") == KingdomScreen.LearningPlay && FlowField<bool>("learningInputFocus")) yield return Press(Key.Tab);
            var options = FlowField<List<MenuEntry>>("choices"); int index = options.FindIndex(item => Array.IndexOf(item.speech, key) >= 0);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "Missing learning menu option: " + key);
            int guard = options.Count + 1;
            while (FlowField<int>("focus") != index && --guard > 0) yield return Press(Key.DownArrow);
            Assert.That(FlowField<int>("focus"), Is.EqualTo(index)); yield return Press(Key.Enter);
        }
        [UnityTest]
        public IEnumerator KeyboardTypesLettersWithoutOldShortcutsOrMusicNotes()
        {
            yield return Press(Key.Escape);
            FlowCall("StartLearning", "advanced-castle-2", false, false); yield return null;
            var notes = new List<int>(); input.Note += notes.Add;
            yield return TypeLearning("rhl");
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("rhl"));
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningPlay));
            yield return Press(Key.F1); Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningHelp));
            yield return SelectLearning("resume");
            yield return Press(Key.Escape); Assert.That(input.LearningMode, Is.False);
            yield return Press(Key.Enter); Assert.That(input.LearningMode, Is.True);
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("rhl"));
            FlowCall("StartLearning", "advanced-forest-1", false, false); yield return null;
            yield return Press(Key.Digit8); Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("8")); Assert.That(notes, Is.Empty);
            yield return Press(Key.Backspace); yield return Press(Key.Numpad5); Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("5"));
            FlowCall("ShowHome", true); yield return null; Assert.That(input.LearningMode, Is.False);
            input.SetMusicMode(true); yield return null; yield return Press(Key.Digit1); Assert.That(notes, Is.EqualTo(new[] {0}));
            input.Note -= notes.Add;
        }
        [UnityTest]
        public IEnumerator TeachingAudioKeepsItsVoiceAndPitchAndCaptionsFollowTheCurrentPhrase()
        {
            yield return Press(Key.Escape);
            save.Settings.voiceId = "xiaoyi"; save.Settings.voiceSpeed = .8f; voice.Apply(save.Settings);
            var source = (AudioSource)typeof(VoiceService).GetField("source", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(voice);
            var captions = new List<string>(); voice.CaptionChanged += captions.Add;
            bool finished = false; voice.SayThen(() => finished = true, "teach_ma3", "learn_empty");
            yield return null; yield return null;
            Assert.That(source.clip, Is.SameAs(Resources.Load<AudioClip>("VoicePacks/xiaoxiao/teach_ma3")));
            Assert.That(source.pitch, Is.EqualTo(1f));
            Assert.That(captions[0], Is.EqualTo(voice.Text("teach_ma3")));
            float deadline = Time.realtimeSinceStartup + 15;
            while (!finished && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(finished, Is.True); Assert.That(source.pitch, Is.EqualTo(.8f));
            Assert.That(captions[captions.Count - 1], Is.EqualTo(voice.Text("learn_empty")));
            voice.CaptionChanged -= captions.Add;
        }
        [UnityTest]
        public IEnumerator CustomLetterShortcutIsSuppressedOnlyInsideLearningInput()
        {
            yield return Press(Key.Escape);
            var actions = (InputActionAsset)typeof(InputService).GetField("actions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(input);
            InputAction pause = actions.FindAction("Shared/Pause", true);
            pause.ApplyBindingOverride(pause.bindings.Count - 1, "<Keyboard>/b");
            FlowCall("StartLearning", "advanced-castle-2", false, false); yield return null;
            yield return Press(Key.B);
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("b"));
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningPlay));
            FlowCall("ShowHome", true); yield return null;
            yield return Press(Key.B);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Exit));
        }
        [UnityTest]
        public IEnumerator ForestPostmanAcceptsWholeWordsAndKeepsSyllableProgress()
        {
            yield return Press(Key.Escape); FlowCall("StartLearning", "advanced-forest-3", false, false); yield return null;
            var session = FlowField<LearningSession>("learning");
            yield return TypeLearning("xiao niao");
            Assert.That(session.State.buffer, Is.EqualTo("xiao niao"));
            yield return Press(Key.Escape); yield return Press(Key.Enter);
            Assert.That(session.State.buffer, Is.EqualTo("xiao niao"));
            yield return Press(Key.Enter);
            Assert.That(session.State.round, Is.EqualTo(1));
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningFeedback));
            yield return Press(Key.Enter); yield return TypeLearning("da"); yield return Press(Key.Enter);
            Assert.That(session.State.part, Is.EqualTo(1)); Assert.That(session.State.buffer, Is.Empty);
            yield return TypeLearning("shu"); yield return Press(Key.Enter);
            Assert.That(session.State.round, Is.EqualTo(2));
            yield return Press(Key.Enter); yield return TypeLearning("xiaoniu"); yield return Press(Key.Enter);
            Assert.That(session.Finished, Is.True); Assert.That(save.Progress.stars, Is.EqualTo(3));
            Assert.That(save.Progress.learningRecords.Count, Is.EqualTo(3));
        }
        [UnityTest]
        public IEnumerator ChineseCandidateCommitIsSeparateFromWholeAnswerAndCanBeDeleted()
        {
            yield return Press(Key.Escape); FlowCall("StartLearning", "advanced-castle-3", false, false); yield return null;
            yield return TypeLearning("shi"); yield return Press(Key.Space);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningCandidates));
            var session = FlowField<LearningSession>("learning"); var target = Array.Find(session.Candidates(), word => word.text == "石");
            yield return SelectLearning(target.speech);
            Assert.That(session.State.draft, Is.EqualTo("石")); Assert.That(session.State.round, Is.Zero); Assert.That(save.Progress.stars, Is.Zero);
            yield return TypeLearning("n"); yield return Press(Key.Backspace);
            Assert.That(session.State.draft, Is.EqualTo("石")); Assert.That(session.State.buffer, Is.Empty);
            yield return Press(Key.Backspace); Assert.That(session.State.draft, Is.Empty);
            yield return TypeLearning("zzzz"); yield return Press(Key.Space);
            Assert.That(session.State.buffer, Is.EqualTo("zzzz")); Assert.That(session.State.candidates, Is.False);
            yield return Press(Key.Escape); yield return Press(Key.Enter);
            Assert.That(session.State.buffer, Is.EqualTo("zzzz"));
            var reload = new SaveService(directory); Assert.That(reload.Progress.LessonProgress(session.Lesson.id).buffer, Is.EqualTo("zzzz"));
        }
        [UnityTest]
        public IEnumerator AllFifteenAdvancedLessonsFinishUsingTheRealInputPages()
        {
            yield return Press(Key.Escape);
            foreach (string region in new[] { "forest", "ocean", "castle", "friendship" }) for (int n = 1; n <= 5; n++) save.Progress.Award(region + "-" + n);
            save.Progress.Award("animal"); save.Progress.Award("concert"); save.Progress.endingSeen = true;
            save.Settings.mathTier = save.Settings.pinyinTier = save.Settings.typingTier = 2;
            foreach (var lesson in Resources.Load<GameContent>("GameContent").lessons)
            {
                FlowCall("StartLearning", lesson.id, false, false); yield return null;
                var session = FlowField<LearningSession>("learning"); int guard = 16;
                while (!session.Finished && --guard > 0)
                {
                    var question = session.Question;
                    if (question.kind == LearningKind.Chinese)
                    {
                        foreach (char c in question.answer)
                        {
                            if (c == '。' || c == '，') { yield return SelectLearning(c == '。' ? "learn_period" : "learn_comma"); continue; }
                            var word = Array.Find(session.Words, item => item.text == c.ToString());
                            yield return TypeLearning(word.code); yield return Press(Key.Space);
                            yield return SelectLearning(word.speech);
                            Assert.That(session.Question.id, Is.EqualTo(question.id), "Candidate commit also submitted a question.");
                        }
                        yield return SelectLearning("learn_submit");
                    }
                    else
                    {
                        while (session.State.buffer.Length > 0) yield return Press(Key.Backspace);
                        string answer = question.kind == LearningKind.Math ? session.CurrentMathAnswer().ToString() : question.kind == LearningKind.Spelling ? question.syllables[session.State.part] : question.answer;
                        yield return TypeLearning(answer);
                        if (question.requireEdit) { yield return Press(Key.Backspace); yield return TypeLearning(answer.Substring(answer.Length - 1)); }
                        yield return Press(Key.Enter);
                    }
                    if (FlowField<KingdomScreen>("screen") == KingdomScreen.LearningFeedback) yield return Press(Key.Enter);
                }
                Assert.That(session.Finished, Is.True, lesson.id);
                Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningReward));
                Assert.That(new SaveService(directory).Progress.completed, Contains.Item(lesson.id));
            }
            Assert.That(save.Progress.stars, Is.EqualTo(111)); Assert.That(save.Progress.learningRecords.Count, Is.EqualTo(45));
            FlowCall("ShowHome", true); Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningEnding));
            yield return Press(Key.Escape); Assert.That(save.Progress.learningEndingSeen, Is.True);
            FlowCall("StartLearning", "advanced-forest-1", true, false); yield return null;
            Assert.That(save.Progress.stars, Is.EqualTo(111), "Repeated reward claim added stars.");
        }
        [UnityTest]
        public IEnumerator GamepadCanEnterAnAnswerAndHelpIsRecordedSeparately()
        {
            yield return Press(Key.Escape); FlowCall("StartLearning", "advanced-forest-1", false, false); yield return null;
            yield return SelectLearning("learn_help"); yield return SelectLearning("learn_assist");
            yield return SelectLearning("learn_keys"); yield return SelectLearning("learn_group_4");
            // This first exercise is 2 + 3. Navigate to the digit using only the gamepad.
            var entries = FlowField<List<MenuEntry>>("choices"); int index = entries.FindIndex(item => Array.IndexOf(item.speech, "n5") >= 0);
            for (int i = 0; i < index; i++) yield return Press(GamepadButton.DpadDown);
            yield return Press(GamepadButton.South);
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("5"));
            yield return SelectLearning("learn_edit"); yield return Press(GamepadButton.South);
            Assert.That(save.Progress.learningRecords.Count, Is.EqualTo(1));
            Assert.That(save.Progress.learningRecords[0].assisted, Is.EqualTo(1));
            Assert.That(save.Progress.learningRecords[0].selected, Is.EqualTo(1));
            Assert.That(save.Progress.learningRecords[0].keyboard, Is.Zero);
        }
        [UnityTest]
        public IEnumerator LearningDraftsRemainIndependentAndSnapshotsRender()
        {
            yield return Press(Key.Escape);
            FlowCall("StartLearning", "advanced-forest-2", false, false); yield return null;
            yield return TypeLearning("4"); CaptureRegion("learning-math");
            FlowCall("StartLearning", "advanced-castle-3", false, false); yield return null;
            yield return TypeLearning("shi"); yield return Press(Key.Space); CaptureRegion("learning-candidates");
            FlowCall("StartLearning", "advanced-forest-2", true, false); yield return null;
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("4"));
            FlowCall("StartLearning", "advanced-castle-3", true, false); yield return null;
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.LearningCandidates));
            Assert.That(FlowField<LearningSession>("learning").State.buffer, Is.EqualTo("shi"));
            save.Settings.highContrast = true;
            FlowCall("StartLearning", "advanced-music-3", false, false); yield return null;
            CaptureRegion("learning-tone-contrast");
        }
    }
}
