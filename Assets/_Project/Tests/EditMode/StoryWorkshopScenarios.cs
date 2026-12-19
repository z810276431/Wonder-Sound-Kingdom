using System;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class StoryWorkshopScenarios
    {
        public static void Combinations(StoryWorkshopDefinition definition)
        {
            definition.Validate();
            var session = new StoryWorkshopSession(definition);
            CoreScenarios.Require(!session.Ready, "A new story was ready before the player chose cards.");
            CoreScenarios.Require(!session.SelectCompanion(0) && !session.SelectSound(0), "Story cards skipped an earlier step.");
            CoreScenarios.Require(!session.SelectScene(-1) && !session.SelectScene(definition.scenes.Length), "Invalid scene was accepted.");

            int combinations = 0;
            for (int scene = 0; scene < definition.scenes.Length; scene++)
                for (int companion = 0; companion < definition.companions.Length; companion++)
                    for (int sound = 0; sound < definition.sounds.Length; sound++)
                    {
                        session = new StoryWorkshopSession(definition);
                        CoreScenarios.Require(session.SelectScene(scene), "Configured scene was rejected.");
                        CoreScenarios.Require(!session.SelectSound(sound), "A sound was accepted before choosing a companion.");
                        CoreScenarios.Require(session.SelectCompanion(companion), "Configured companion was rejected.");
                        CoreScenarios.Require(session.SelectSound(sound) && session.Ready, "A valid story combination did not complete.");
                        CoreScenarios.Require(session.Scene == definition.scenes[scene] && session.Companion == definition.companions[companion] && session.Sound == definition.sounds[sound], "Selected story cards changed.");
                        combinations++;
                    }

            CoreScenarios.Require(combinations == 27, "Expected 27 freely combinable stories.");
            CoreScenarios.Require(session.SelectScene(1) && !session.Ready && session.Companion == null && session.Sound == null, "Changing scenes did not reset dependent choices.");

            var invalid = new StoryWorkshopDefinition { openingKey = "../unsafe", endingKey = "story_3", scenes = definition.scenes, companions = definition.companions, sounds = definition.sounds };
            bool rejected = false;
            try { invalid.Validate(); } catch (ArgumentException) { rejected = true; }
            CoreScenarios.Require(rejected, "Unsafe narration key was accepted.");
        }
    }
}
