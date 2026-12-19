using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed partial class NavigationTests
    {
        [UnityTest]
        public IEnumerator KeyboardBuildsAndPlaysAStoryWithoutSavingOrAwardingStars()
        {
            yield return Press(Key.Escape);
            var source = (AudioSource)typeof(VoiceService).GetField("source", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(voice);
            source.pitch = 4;
            int stars = save.Progress.stars;
            string activeGame = save.Progress.activeGame;

            yield return ChooseRegion("story_workshop_menu");
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.StoryWorkshop));
            yield return ChooseRegion("forest_region");
            yield return ChooseRegion("bird");
            yield return ChooseRegion("sound_rain");

            StoryWorkshopSession session = FlowField<StoryWorkshopSession>("storyWorkshop");
            Assert.That(session.Ready, Is.True);
            Assert.That(session.Scene.id, Is.EqualTo("forest"));
            Assert.That(session.Companion.id, Is.EqualTo("bird"));
            Assert.That(session.Sound.id, Is.EqualTo("rain"));
            string[] visible = root.GetComponentsInChildren<TextMeshProUGUI>().Select(label => label.text).ToArray();
            Assert.That(visible.Any(text => text.Contains("奇妙森林")), Is.True);
            Assert.That(visible.Any(text => text.Contains("小鸟")), Is.True);
            Assert.That(visible.Any(text => text.Contains("雨点")), Is.True);

            yield return ChooseRegion("story_workshop_play");
            float deadline = Time.realtimeSinceStartup + 45;
            while (FlowField<bool>("storyWorkshopPlaying") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(FlowField<bool>("storyWorkshopPlaying"), Is.False, "Story playback did not finish.");
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.StoryWorkshop));
            Assert.That(save.Progress.stars, Is.EqualTo(stars), "Free creation must not award stars.");
            Assert.That(save.Progress.activeGame, Is.EqualTo(activeGame), "Free creation must not replace saved adventures.");

            yield return Press(Key.L);
            Assert.That(FlowField<bool>("storyWorkshopPlaying"), Is.True, "L should replay the assembled story.");
            yield return Press(Key.Escape);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Home));
            Assert.That(FlowField<bool>("storyWorkshopPlaying"), Is.False, "Leaving the page should stop playback.");
            Assert.That(save.Progress.stars, Is.EqualTo(stars));
        }

        [UnityTest]
        public IEnumerator GamepadCanCreateAndCancelAStory()
        {
            yield return Press(GamepadButton.East);
            yield return ChooseStoryWorkshopGamepad("story_workshop_menu");
            yield return ChooseStoryWorkshopGamepad("ocean_title");
            yield return ChooseStoryWorkshopGamepad("frog");
            yield return ChooseStoryWorkshopGamepad("sound_bell");
            yield return ChooseStoryWorkshopGamepad("story_workshop_play");
            Assert.That(FlowField<bool>("storyWorkshopPlaying"), Is.True);
            yield return Press(GamepadButton.East);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Home));
            Assert.That(FlowField<bool>("storyWorkshopPlaying"), Is.False);
            Assert.That(save.Progress.completed, Is.Empty);
            Assert.That(save.Progress.stars, Is.Zero);
        }

        private IEnumerator ChooseStoryWorkshopGamepad(string speech)
        {
            var options = FlowField<List<MenuEntry>>("choices");
            int index = options.FindIndex(option => option.speech.Contains(speech));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "Missing gamepad story workshop choice: " + speech);
            int guard = options.Count + 1;
            while (FlowField<int>("focus") != index && --guard > 0) yield return Press(GamepadButton.DpadDown);
            Assert.That(FlowField<int>("focus"), Is.EqualTo(index));
            yield return Press(GamepadButton.South);
        }
    }
}
