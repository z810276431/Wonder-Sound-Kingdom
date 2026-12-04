using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed partial class NavigationTests
    {
        private T FlowField<T>(string name) { return (T)typeof(GameFlowManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(flow); }
        private void FlowCall(string name, params object[] args) { typeof(GameFlowManager).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(flow, args); }
        private IEnumerator RegionReady()
        {
            float deadline = Time.realtimeSinceStartup + 45;
            while (FlowField<bool>("regionBusy") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(FlowField<bool>("regionBusy"), Is.False, "A region sound/confirmation never released input.");
        }
        private IEnumerator ChooseRegion(string speech)
        {
            yield return RegionReady();
            var options = FlowField<List<MenuEntry>>("choices");
            int index = options.FindIndex(option => Array.IndexOf(option.speech, speech) >= 0);
            if (index < 0)
            {
                RegionSession current = FlowField<RegionSession>("regional");
                Assert.Fail("Missing choice: " + speech + " screen=" + FlowField<KingdomScreen>("screen") + " task=" + (current == null ? "none" : current.Level.id) + " options=" + string.Join(",", options.ConvertAll(option => option.speech[0]).ToArray()));
            }
            int guard = options.Count + 1;
            while (FlowField<int>("focus") != index && --guard > 0) yield return Press(Key.DownArrow);
            Assert.That(FlowField<int>("focus"), Is.EqualTo(index), "Keyboard could not focus " + speech);
            yield return Press(Key.Enter);
        }
        [UnityTest]
        public IEnumerator OceanIsReachableFromHomeAndPausesDuringDirectionAudio()
        {
            yield return Press(Key.Escape);
            yield return Press(Key.DownArrow); yield return Press(Key.DownArrow); yield return Press(Key.Enter);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.RegionIntro));
            yield return Press(Key.Enter); yield return Press(Key.Enter); yield return Press(Key.Enter);
            Assert.That(save.Progress.activeGame, Is.EqualTo("ocean"));
            yield return Press(Key.UpArrow);
            Assert.That(save.Progress.ocean.checkpoint.y, Is.EqualTo(1));
            yield return Press(Key.L); yield return Press(Key.RightArrow);
            Assert.That(save.Progress.ocean.checkpoint.x, Is.Zero, "Movement leaked during directional guidance.");
            yield return Press(Key.Escape); yield return Press(Key.Enter); yield return Press(Key.RightArrow);
            Assert.That(save.Progress.ocean.checkpoint.x, Is.EqualTo(1), "Guidance cancellation locked movement.");
            var reloaded = new SaveService(directory);
            Assert.That(reloaded.Progress.ocean.checkpoint.x, Is.EqualTo(1));
            Assert.That(reloaded.Progress.completed, Is.Empty);
        }
        [UnityTest]
        public IEnumerator OceanHeldDirectionUsesRepeatDelayAndForestCanContinueAfterRegionSwitch()
        {
            yield return Press(Key.Escape);
            FlowCall("ShowForestRegion"); yield return Press(Key.Enter); yield return Press(Key.Enter); yield return Press(Key.Enter);
            yield return Press(Key.UpArrow);
            Assert.That(save.Progress.forestInProgress, Is.True);
            yield return Press(Key.Escape);
            FlowCall("ShowRegion", "ocean", false); yield return Press(Key.Enter);
            FlowCall("StartRegionLevel", 0, false); yield return Press(Key.Enter);
            InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.UpArrow)); yield return null;
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(save.Progress.ocean.checkpoint.y, Is.EqualTo(1), "Redrawing the map bypassed key repeat delay.");
            InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return null;
            yield return Press(Key.Escape);
            FlowCall("ShowForestRegion"); yield return ChooseRegion("reg_continue_forest");
            Assert.That(save.Progress.activeGame, Is.EqualTo("forest"));
            Assert.That(save.Progress.playerY, Is.EqualTo(1));
            Assert.That(save.Progress.ocean.checkpoint.y, Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator FinishedRegionalCheckpointCanClaimItsInterruptedReward()
        {
            yield return Press(Key.Escape);
            save.Progress.ocean.introSeen = true;
            save.Progress.ocean.level = 0;
            save.Progress.ocean.checkpoint = new RegionCheckpoint { stage = 1, x = 2, y = 2, finished = true };
            save.SaveProgress();
            FlowCall("ShowRegion", "ocean", false);
            yield return ChooseRegion("reg_resume");
            Assert.That(save.Progress.completed, Contains.Item("ocean-1"));
            Assert.That(save.Progress.stars, Is.EqualTo(3));
            FlowCall("StartRegionLevel", 0, true);
            Assert.That(save.Progress.stars, Is.EqualTo(3), "Recovered completed checkpoint granted a duplicate reward.");
        }
        [UnityTest]
        public IEnumerator EveryNewLevelCanBeCompletedThroughKeyboardChoices()
        {
            yield return Press(Key.Escape);
            // Faster narration for test duration; playback and its completion callbacks still run.
            var source = (AudioSource)typeof(VoiceService).GetField("source", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(voice);
            source.pitch = 3;
            var definitions = Resources.Load<GameContent>("GameContent").regions;
            foreach (RegionDefinition definition in definitions)
            {
                FlowCall("ShowRegion", definition.id, false); yield return Press(Key.Enter);
                for (int n = 0; n < definition.levels.Length; n++)
                {
                    RegionLevel level = definition.levels[n];
                    FlowCall("StartRegionLevel", n, false); yield return Press(Key.Enter);
                    RegionSession session = FlowField<RegionSession>("regional");
                    switch (level.task)
                    {
                        case RegionTask.Map:
                            while (!session.State.finished)
                            {
                                var route = PathFinder.Find(level.map, session.Position, level.targets[session.State.stage]);
                                foreach (var point in route)
                                    yield return Press(point.x > session.Position.x ? Key.RightArrow : point.x < session.Position.x ? Key.LeftArrow : point.y > session.Position.y ? Key.UpArrow : Key.DownArrow);
                            }
                            break;
                        case RegionTask.Password: case RegionTask.Order:
                            foreach (SoundSequence sequence in level.sequences)
                            {
                                yield return RegionReady();
                                foreach (int value in sequence.values) yield return ChooseRegion(level.options[value]);
                                yield return ChooseRegion("reg_check");
                            }
                            if (!session.State.finished) yield return ChooseRegion("reg_light");
                            break;
                        case RegionTask.Pairs:
                            for (int i = 0; i < level.cards.Length; i++)
                            {
                                if (session.State.matched.Contains(i)) continue;
                                yield return ChooseRegion("n" + (i + 1));
                                int mate = session.MatchingCard();
                                yield return ChooseRegion("n" + (mate + 1));
                            }
                            break;
                        case RegionTask.Quiz:
                            foreach (RegionQuestion q in level.questions) yield return ChooseRegion(q.options[q.answer]);
                            break;
                        case RegionTask.Clues:
                            yield return ChooseRegion("reg_clue_one"); yield return RegionReady();
                            yield return ChooseRegion("reg_clue_two"); yield return RegionReady();
                            yield return ChooseRegion(level.options[level.answer]); yield return ChooseRegion("reg_clock");
                            break;
                        case RegionTask.Invitation: case RegionTask.Sharing:
                            yield return ChooseRegion(level.options[1]); yield return RegionReady(); yield return ChooseRegion("reg_accept");
                            break;
                        case RegionTask.Turns:
                            yield return ChooseRegion(level.options[2]);
                            for (int i = 0; i < 3; i++) { yield return ChooseRegion("reg_turn"); yield return RegionReady(); }
                            break;
                        case RegionTask.Bridge:
                            for (int i = 0; i < 6; i++) yield return ChooseRegion(level.options[i % 3]);
                            break;
                        case RegionTask.Music:
                            yield return ChooseRegion(level.options[2]);
                            float deadline = Time.realtimeSinceStartup + 45;
                            while (FlowField<MusicSession>("concert").Listening && Time.realtimeSinceStartup < deadline) yield return null;
                            var music = FlowField<MusicSession>("concert"); Assert.That(music.Listening, Is.False);
                            yield return Press(Key.UpArrow); yield return Press(Key.LeftArrow);
                            Assert.That(music.NoteIndex, Is.Zero, "Arrows played celebration notes.");
                            foreach (int note in level.sequences[2].values) yield return Press(new[] { Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8 }[note]);
                            Assert.That(save.Progress.completed, Does.Not.Contain("concert"));
                            yield return Press(Key.Escape); yield return Press(Key.Enter);
                            Assert.That(FlowField<RegionSession>("regional").State.stage, Is.EqualTo(1), "Pause lost completed celebration music.");
                            yield return ChooseRegion("reg_celebrate"); yield return RegionReady();
                            break;
                    }
                    Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Reward), level.id);
                    Assert.That(save.Progress.completed, Contains.Item(level.id), level.id);
                    Assert.That(new SaveService(directory).Progress.completed, Contains.Item(level.id), "Reward not persisted: " + level.id);
                }
            }
            Assert.That(save.Progress.stars, Is.EqualTo(45));
            foreach (string id in new[] { "forest-1", "forest-2", "forest-3", "forest-4", "forest-5", "animal", "concert" }) save.Progress.Award(id);
            FlowCall("ShowHome", true);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Ending));
            yield return Press(Key.Escape);
            Assert.That(new SaveService(directory).Progress.endingSeen, Is.True);
            FlowCall("ShowHome", true);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Home));
            Assert.That(save.Progress.stars, Is.EqualTo(66));
        }
        [UnityTest]
        public IEnumerator CastleMismatchAndIndependentRegionProgressSurvivePause()
        {
            yield return Press(Key.Escape);
            FlowCall("ShowRegion", "castle", false); yield return Press(Key.Enter);
            FlowCall("StartRegionLevel", 0, false); yield return Press(Key.Enter);
            yield return ChooseRegion("n1"); yield return ChooseRegion("n2");
            Assert.That(FlowField<RegionSession>("regional").Mismatch, Is.True);
            yield return Press(Key.Escape); yield return Press(Key.Enter);
            Assert.That(FlowField<RegionSession>("regional").FirstCard, Is.EqualTo(-1));
            yield return ChooseRegion("n1"); yield return ChooseRegion("n3");
            yield return RegionReady(); yield return Press(Key.Escape);
            FlowCall("ShowRegion", "friendship", false); yield return Press(Key.Enter);
            FlowCall("StartRegionLevel", 0, false); yield return Press(Key.Enter);
            var loaded = new SaveService(directory);
            CollectionAssert.AreEquivalent(new[] {0,2}, loaded.Progress.castle.checkpoint.matched);
            Assert.That(loaded.Progress.friendship.level, Is.Zero);
        }
    }
}
