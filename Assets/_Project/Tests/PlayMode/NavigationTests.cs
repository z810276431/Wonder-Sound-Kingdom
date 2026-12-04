using System;
using System.Collections;
using System.IO;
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
        private GameObject root;
        private Keyboard keyboard;
        private Gamepad gamepad;
        private SaveService save;
        private InputService input;
        private VoiceService voice;
        private GameFlowManager flow;
        private string directory;
        private InputSettings previousInputSettings;
        private InputSettings testInputSettings;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            directory = Path.Combine(Application.temporaryCachePath, "wonder-sound-playmode-" + Guid.NewGuid().ToString("N"));
            previousInputSettings = InputSystem.settings;
            testInputSettings = UnityEngine.Object.Instantiate(previousInputSettings);
            // A batch-mode test has no focused Game View. Route virtual keyboard events like a player,
            // matching Input System's own test fixture, and restore the user's settings in teardown.
            testInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = testInputSettings;
            root = new GameObject("Navigation test", typeof(AudioListener));
            keyboard = InputSystem.AddDevice<Keyboard>(); gamepad = InputSystem.AddDevice<Gamepad>();
            save = new SaveService(directory);
            var audio = root.AddComponent<AudioService>(); audio.Initialize(save.Settings);
            voice = root.AddComponent<VoiceService>(); voice.Initialize(audio.VoiceGroup); voice.Apply(save.Settings); audio.ConnectVoice(voice);
            input = root.AddComponent<InputService>(); input.Initialize("");
            var view = root.AddComponent<GameView>(); view.Initialize(save.Settings);
            flow = root.AddComponent<GameFlowManager>(); flow.Initialize(input, voice, audio, save, view, Resources.Load<GameContent>("GameContent"), root.AddComponent<UpdateService>());
            yield return null;
        }
        [UnityTest]
        public IEnumerator KeyboardCanStartMovePauseAndContinueDuringAHint()
        {
            yield return Press(Key.Escape); // Explicitly skip the first-launch story.
            yield return Press(Key.Enter); // Forest region.
            yield return Press(Key.Enter); // Forest levels.
            yield return Press(Key.Enter); // First-time tutorial.
            yield return Press(Key.Enter); // Start forest.
            Assert.That(save.Progress.activeGame, Is.EqualTo("forest"));
            yield return Press(Key.UpArrow);
            Assert.That(save.Progress.playerY, Is.EqualTo(1));
            yield return Press(Key.L);
            yield return Press(Key.RightArrow);
            Assert.That(save.Progress.playerX, Is.EqualTo(0), "Movement must wait for the direction hint.");
            yield return Press(Key.Escape);
            yield return Press(Key.Enter);
            yield return Press(Key.RightArrow);
            Assert.That(save.Progress.playerX, Is.EqualTo(1), "Pause/resume during a hint must not lock movement.");
        }
        [UnityTest]
        public IEnumerator GamepadCanFinishTheFirstLevelAndReceiveOneReward()
        {
            yield return Press(GamepadButton.East); // Skip story.
            yield return Press(GamepadButton.South); // Forest region.
            yield return Press(GamepadButton.South); // Levels.
            yield return Press(GamepadButton.South); // Tutorial.
            yield return Press(GamepadButton.South); // Start.
            Assert.That(save.Progress.activeGame, Is.EqualTo("forest"));
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.DpadRight);
            yield return Press(GamepadButton.DpadRight);
            Assert.That(save.Progress.completed, Contains.Item("forest-1"));
            Assert.That(save.Progress.stars, Is.EqualTo(3));
            Assert.That(save.Progress.activeGame, Is.Empty);
            var persisted = new SaveService(directory);
            Assert.That(persisted.Progress.stars, Is.EqualTo(3));
        }
        [UnityTest]
        public IEnumerator FirstLaunchStoryCanFinishOrSkipAndIsPersisted()
        {
            Assert.That(save.Progress.storyCompleted, Is.False);
            for (int i = 0; i < 4; i++) yield return Press(Key.Enter);
            Assert.That(save.Progress.storyCompleted, Is.True);
            Assert.That(new SaveService(directory).Progress.storyCompleted, Is.True);
            Assert.That(save.Progress.stars, Is.Zero, "Story should not award gameplay stars.");
            yield return Press(Key.Enter); // Reached the forest region, not another story page.
            yield return Press(Key.Enter); // Forest levels.
            yield return Press(Key.Enter); // Tutorial.
            yield return Press(Key.Enter); // Play.
            Assert.That(save.Progress.activeGame, Is.EqualTo("forest"));
        }
        [UnityTest]
        public IEnumerator EightNumberKeysAndNumpadProduceMatchingNotesAndArrowsDoNot()
        {
            var notes = new System.Collections.Generic.List<int>(); input.Note += notes.Add;
            input.SetMusicMode(true);
            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
            Key[] numpad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8 };
            foreach (Key key in digits) yield return Press(key);
            foreach (Key key in numpad) yield return Press(key);
            yield return Press(Key.UpArrow); yield return Press(Key.DownArrow); yield return Press(Key.LeftArrow); yield return Press(Key.RightArrow);
            CollectionAssert.AreEqual(new[] { 0,1,2,3,4,5,6,7,0,1,2,3,4,5,6,7 }, notes);
            input.SetMusicMode(false); yield return Press(Key.Digit1);
            Assert.That(notes.Count, Is.EqualTo(16), "Notes leaked outside the music action map.");
            input.Note -= notes.Add;
        }
        [UnityTest]
        public IEnumerator MusicGamepadButtonsDoNotAlsoConfirmCancelOrRequestHelp()
        {
            var notes = new System.Collections.Generic.List<int>();
            var commands = new System.Collections.Generic.List<GameCommand>();
            input.Note += notes.Add; input.Command += commands.Add; input.SetMusicMode(true);
            foreach (GamepadButton button in new[] { GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.LeftTrigger, GamepadButton.RightTrigger }) yield return Press(button);
            CollectionAssert.AreEqual(new[] {0,1,2,3,4,5,6,7}, notes);
            Assert.That(commands, Is.Empty, "Music buttons triggered menu/help actions.");
            input.Note -= notes.Add; input.Command -= commands.Add;
        }
        [UnityTest]
        public IEnumerator VoiceSelectionChangesPlaybackAndSurvivesReload()
        {
            save.Settings.voiceId = "xiaoyi"; save.SaveSettings(); voice.Apply(save.Settings);
            Assert.That(voice.CurrentVoiceId, Is.EqualTo("xiaoyi"));
            Assert.That(new SaveService(directory).Settings.voiceId, Is.EqualTo("xiaoyi"));
            bool completed = false; voice.SayThen(() => completed = true, "note_7");
            float deadline = Time.realtimeSinceStartup + 8;
            while (!completed && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(completed, Is.True, "Selected offline neural voice did not complete playback.");
        }
        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
        }
        private IEnumerator Press(GamepadButton button)
        {
            GamepadState pressed = new GamepadState();
            if (button == GamepadButton.LeftTrigger) pressed.leftTrigger = 1;
            else if (button == GamepadButton.RightTrigger) pressed.rightTrigger = 1;
            else pressed = pressed.WithButton(button);
            InputSystem.QueueStateEvent(gamepad, pressed); yield return null;
            InputSystem.QueueStateEvent(gamepad, new GamepadState()); yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UnityEngine.Object.Destroy(root); yield return null;
            InputSystem.RemoveDevice(keyboard); InputSystem.RemoveDevice(gamepad);
            InputSystem.settings = previousInputSettings;
            UnityEngine.Object.Destroy(testInputSettings);
            string resolved = Path.GetFullPath(directory);
            string expected = Path.GetFullPath(Application.temporaryCachePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "wonder-sound-playmode-";
            Assert.That(resolved.StartsWith(expected, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(resolved)) Directory.Delete(resolved, true);
        }
    }
}
