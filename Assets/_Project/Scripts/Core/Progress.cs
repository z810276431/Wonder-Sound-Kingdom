using System;
using System.Collections.Generic;

namespace WonderSound.Core
{
    public enum SoundMode { Headphones, Speakers, Mono }

    [Serializable]
    public sealed class AccessibilitySettings
    {
        public int schemaVersion = 1;
        public bool blindMode = true;
        public bool highContrast;
        public bool largeText = true;
        public bool directionalAudio = true;
        public SoundMode soundMode = SoundMode.Speakers;
        public float voiceVolume = 1f;
        public float effectsVolume = 0.8f;
        public float musicVolume = 0.25f;
        public float voiceSpeed = 1f;
        public float brightness = 1f;
        public string voiceId = "xiaoxiao";
        public string bindingOverrides = "";
        public int mathTier, pinyinTier, typingTier;
        public void Normalize()
        {
            // Speech remains audible; silent navigation is unsafe for the default audience.
            voiceVolume = Clamp(voiceVolume, 0.2f, 1f, 1f);
            effectsVolume = Clamp(effectsVolume, 0, 1f, 0.8f);
            musicVolume = Clamp(musicVolume, 0, 1f, 0.25f);
            voiceSpeed = Clamp(voiceSpeed, 0.75f, 1.25f, 1f);
            brightness = Clamp(brightness, 0.65f, 1.15f, 1f);
            if (!Enum.IsDefined(typeof(SoundMode), soundMode)) soundMode = SoundMode.Speakers;
            mathTier = Math.Max(0, Math.Min(2, mathTier)); pinyinTier = Math.Max(0, Math.Min(2, pinyinTier)); typingTier = Math.Max(0, Math.Min(2, typingTier));
            if (bindingOverrides == null) bindingOverrides = "";
            if (voiceId != "xiaoxiao" && voiceId != "xiaoyi" && voiceId != "yunxi" && voiceId != "huihui" && voiceId != "doubao") voiceId = "xiaoxiao";
        }
        private static float Clamp(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Math.Max(min, Math.Min(max, value));
        }
    }

    [Serializable]
    public sealed class PlayerSaveData
    {
        public int schemaVersion = 3;
        public int stars;
        public List<string> completed = new List<string>();
        public string selectedPet = "rabbit";
        public string activeGame = "";
        public int activeLevel;
        public int playerX;
        public int playerY;
        public int moves;
        public int animalRound;
        public int concertRound;
        public bool tutorialComplete;
        public bool storyCompleted;
        public bool forestInProgress;
        public bool animalInProgress;
        public bool concertInProgress;
        public bool endingSeen;
        public bool learningIntroSeen, learningEndingSeen;
        public string activeLesson = "";
        public List<LearningCheckpoint> learning = new List<LearningCheckpoint>();
        public List<LearningRecord> learningRecords = new List<LearningRecord>();
        public bool LearningComplete { get { foreach (string region in LearningIds.Regions) for (int i = 1; i <= 3; i++) if (!completed.Contains("advanced-" + region + "-" + i)) return false; return true; } }
        public LearningCheckpoint LessonProgress(string id) { return learning.Find(item => item.lessonId == id); }
        public RegionProgress ocean = new RegionProgress();
        public RegionProgress castle = new RegionProgress();
        public RegionProgress friendship = new RegionProgress();
        public static bool IsRegion(string id) { return id == "ocean" || id == "castle" || id == "friendship"; }
        public static bool ValidReward(string id)
        {
            if (id == "animal" || id == "concert" || LearningIds.Valid(id)) return true;
            foreach (string prefix in new[] { "forest", "ocean", "castle", "friendship" })
                for (int i = 1; i <= 5; i++) if (id == prefix + "-" + i) return true;
            return false;
        }
        public RegionProgress Region(string id)
        {
            if (id == "ocean") return ocean;
            if (id == "castle") return castle;
            if (id == "friendship") return friendship;
            throw new ArgumentException("Unknown region.");
        }
        public bool RegionComplete(string id)
        {
            if (id == "concert") return completed.Contains("concert");
            for (int i = 1; i <= 5; i++) if (!completed.Contains(id + "-" + i)) return false;
            return id != "forest" || completed.Contains("animal");
        }
        public bool KingdomComplete { get { return RegionComplete("forest") && RegionComplete("concert") && RegionComplete("ocean") && RegionComplete("castle") && RegionComplete("friendship"); } }
        public bool Award(string id)
        {
            if (!ValidReward(id) || completed.Contains(id)) return false;
            completed.Add(id);
            stars = completed.Count * 3;
            return true;
        }
        public void Normalize()
        {
            if (schemaVersion == 1)
            {
                forestInProgress = activeGame == "forest";
                animalInProgress = activeGame == "animal";
                concertInProgress = activeGame == "concert";
            }
            if (completed == null) completed = new List<string>();
            var valid = new List<string>();
            foreach (string id in completed)
                if (ValidReward(id) && !valid.Contains(id)) valid.Add(id);
            completed = valid;
            stars = completed.Count * 3;
            if (selectedPet != "rabbit" && (selectedPet != "owl" || stars < 9)) selectedPet = "rabbit";
            if (activeGame != "forest" && activeGame != "animal" && activeGame != "concert" && !IsRegion(activeGame) && activeGame != "learning") activeGame = "";
            activeLevel = Math.Max(0, Math.Min(4, activeLevel));
            animalRound = Math.Max(0, Math.Min(2, animalRound));
            concertRound = Math.Max(0, Math.Min(2, concertRound));
            moves = Math.Max(0, moves);
            if (learning == null) learning = new List<LearningCheckpoint>();
            var lessons = new HashSet<string>();
            learning.RemoveAll(item => item == null || !LearningIds.Valid(item.lessonId) || !lessons.Add(item.lessonId));
            foreach (var item in learning) item.Normalize();
            if (learningRecords == null) learningRecords = new List<LearningRecord>();
            var records = new HashSet<string>();
            learningRecords.RemoveAll(item => item == null || !LearningIds.Valid(item.lessonId) || string.IsNullOrEmpty(item.questionId) || !records.Add(item.lessonId + "/" + item.questionId + "/" + item.version));
            foreach (var item in learningRecords) item.Normalize();
            if (!LearningIds.Valid(activeLesson) || LessonProgress(activeLesson) == null) { activeLesson = ""; if (activeGame == "learning") activeGame = ""; }
            if (ocean == null) ocean = new RegionProgress();
            if (castle == null) castle = new RegionProgress();
            if (friendship == null) friendship = new RegionProgress();
            foreach (string region in new[] { "ocean", "castle", "friendship" })
            {
                RegionProgress progress = Region(region); progress.Normalize();
                if (progress.level > 0 && !completed.Contains(region + "-" + progress.level)) { progress.level = -1; progress.checkpoint = null; }
                if (activeGame == region && progress.level < 0) activeGame = "";
            }
        }
    }
}
