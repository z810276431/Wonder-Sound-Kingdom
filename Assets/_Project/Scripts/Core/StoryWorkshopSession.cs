using System;
using System.Collections.Generic;

namespace WonderSound.Core
{
    [Serializable]
    public sealed class StoryWorkshopSceneChoice
    {
        public string id;
        public string label;
        public string speechKey;
        public string narrationKey;
    }

    [Serializable]
    public sealed class StoryWorkshopCardChoice
    {
        public string id;
        public string label;
        public string speechKey;
        public string cue;
    }

    [Serializable]
    public sealed class StoryWorkshopDefinition
    {
        public string openingKey;
        public string endingKey;
        public StoryWorkshopSceneChoice[] scenes;
        public StoryWorkshopCardChoice[] companions;
        public StoryWorkshopCardChoice[] sounds;

        public void Validate()
        {
            if (!ValidKey(openingKey) || !ValidKey(endingKey)) throw new ArgumentException("Invalid story workshop narration.");
            ValidateScenes(scenes);
            ValidateCards(companions);
            ValidateCards(sounds);
        }

        private static void ValidateScenes(StoryWorkshopSceneChoice[] choices)
        {
            if (choices == null || choices.Length < 2) throw new ArgumentException("Story workshop needs at least two choices per step.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (StoryWorkshopSceneChoice choice in choices)
            {
                if (choice == null || !ValidKey(choice.id) || string.IsNullOrWhiteSpace(choice.label) || !ValidKey(choice.speechKey) ||
                    !ValidKey(choice.narrationKey) || !ids.Add(choice.id))
                    throw new ArgumentException("Invalid story workshop choice.");
            }
        }

        private static void ValidateCards(StoryWorkshopCardChoice[] choices)
        {
            if (choices == null || choices.Length < 2) throw new ArgumentException("Story workshop needs at least two choices per step.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (StoryWorkshopCardChoice choice in choices)
            {
                if (choice == null || !ValidKey(choice.id) || string.IsNullOrWhiteSpace(choice.label) || !ValidKey(choice.speechKey) ||
                    !ValidKey(choice.cue) || !ids.Add(choice.id))
                    throw new ArgumentException("Invalid story workshop choice.");
            }
        }

        private static bool ValidKey(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char character in value)
                if (!(character >= 'a' && character <= 'z') && !(character >= '0' && character <= '9') && character != '_') return false;
            return true;
        }
    }

    public sealed class StoryWorkshopSession
    {
        private readonly StoryWorkshopDefinition definition;
        public int SceneIndex { get; private set; }
        public int CompanionIndex { get; private set; }
        public int SoundIndex { get; private set; }
        public bool Ready { get { return Scene != null && Companion != null && Sound != null; } }
        public StoryWorkshopSceneChoice Scene { get { return Choice(definition.scenes, SceneIndex); } }
        public StoryWorkshopCardChoice Companion { get { return Choice(definition.companions, CompanionIndex); } }
        public StoryWorkshopCardChoice Sound { get { return Choice(definition.sounds, SoundIndex); } }
        public string OpeningKey { get { return definition.openingKey; } }
        public string EndingKey { get { return definition.endingKey; } }

        public StoryWorkshopSession(StoryWorkshopDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException("definition");
            definition.Validate();
            this.definition = definition;
            SceneIndex = CompanionIndex = SoundIndex = -1;
        }

        public bool SelectScene(int index)
        {
            if (!ValidIndex(definition.scenes, index)) return false;
            SceneIndex = index;
            CompanionIndex = SoundIndex = -1;
            return true;
        }

        public bool SelectCompanion(int index)
        {
            if (Scene == null || !ValidIndex(definition.companions, index)) return false;
            CompanionIndex = index;
            SoundIndex = -1;
            return true;
        }

        public bool SelectSound(int index)
        {
            if (Companion == null || !ValidIndex(definition.sounds, index)) return false;
            SoundIndex = index;
            return true;
        }

        private static T Choice<T>(T[] choices, int index) where T : class
        { return ValidIndex(choices, index) ? choices[index] : null; }
        private static bool ValidIndex<T>(T[] choices, int index) where T : class
        { return choices != null && index >= 0 && index < choices.Length; }
    }
}
