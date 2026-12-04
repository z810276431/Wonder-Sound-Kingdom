using System;
using System.IO;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed class SaveService
    {
        private readonly AtomicStore<PlayerSaveData> progressStore;
        private readonly AtomicStore<AccessibilitySettings> settingsStore;
        public PlayerSaveData Progress { get; private set; }
        public AccessibilitySettings Settings { get; private set; }
        public bool Recovered { get; private set; }
        public event Action SaveFailed;
        public SaveService(string directory)
        {
            progressStore = new AtomicStore<PlayerSaveData>(Path.Combine(directory, "save.json"), value => JsonUtility.ToJson(value, true), DecodeProgress, value => value.Normalize());
            settingsStore = new AtomicStore<AccessibilitySettings>(Path.Combine(directory, "settings.json"), value => JsonUtility.ToJson(value, true), DecodeSettings, value => value.Normalize());
            Progress = progressStore.Load();
            Settings = settingsStore.Load();
            Recovered = progressStore.Recovered || settingsStore.Recovered;
        }
        private static PlayerSaveData DecodeProgress(string json)
        {
            if (!json.Contains("\"schemaVersion\"") || !json.Contains("\"completed\"")) throw new FormatException("Invalid progress file.");
            var value = JsonUtility.FromJson<PlayerSaveData>(json);
            if (value == null || value.schemaVersion != 1) throw new FormatException("Unsupported save version.");
            return value;
        }
        private static AccessibilitySettings DecodeSettings(string json)
        {
            if (!json.Contains("\"schemaVersion\"") || !json.Contains("\"voiceVolume\"")) throw new FormatException("Invalid settings file.");
            var value = JsonUtility.FromJson<AccessibilitySettings>(json);
            if (value == null || value.schemaVersion != 1) throw new FormatException("Unsupported settings version.");
            return value;
        }
        public bool SaveProgress() { return TrySave(() => progressStore.Save(Progress)); }
        public bool SaveSettings() { return TrySave(() => settingsStore.Save(Settings)); }
        private bool TrySave(Action action)
        {
            try { action(); return true; }
            catch (Exception exception)
            {
                if (!(exception is IOException) && !(exception is UnauthorizedAccessException)) throw;
                Debug.LogWarning("Could not save locally: " + exception.Message);
                if (SaveFailed != null) SaveFailed();
                return false;
            }
        }
    }
}
