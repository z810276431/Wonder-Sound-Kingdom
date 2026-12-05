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
        public bool ProgressReadOnly { get; private set; }
        public bool Migrated { get; private set; }
        public bool StartupSaveFailed { get; private set; }
        public event Action SaveFailed;
        public SaveService(string directory)
        {
            string path = Path.Combine(directory, "save.json");
            progressStore = new AtomicStore<PlayerSaveData>(path, value => JsonUtility.ToJson(value, true), DecodeProgress, value => value.Normalize());
            settingsStore = new AtomicStore<AccessibilitySettings>(Path.Combine(directory, "settings.json"), value => JsonUtility.ToJson(value, true), DecodeSettings, value => value.Normalize());
            try { Progress = progressStore.Load(); }
            catch (UnsupportedSaveVersionException) { Progress = new PlayerSaveData(); ProgressReadOnly = true; }
            Settings = settingsStore.Load();
            Recovered = progressStore.Recovered || settingsStore.Recovered;
            if (Progress.schemaVersion < 3 && !ProgressReadOnly)
            {
                try
                {
                    PreserveLegacy(path); PreserveLegacy(path + ".bak");
                    Progress.schemaVersion = 3;
                    Migrated = SaveProgress(); StartupSaveFailed = !Migrated;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
                    ProgressReadOnly = true; StartupSaveFailed = true;
                    Debug.LogWarning("Original save backup could not be created: " + ex.Message);
                }
            }
        }
        private static void PreserveLegacy(string path)
        {
            if (!File.Exists(path)) return;
            string json = File.ReadAllText(path);
            PlayerSaveData old;
            try { old = DecodeProgress(json); }
            catch (FormatException) { return; }
            catch (UnsupportedSaveVersionException) { throw new IOException("A newer backup must be preserved by its original game version."); }
            if (old.schemaVersion < 1 || old.schemaVersion > 2) return;
            string backup = path + ".v" + old.schemaVersion + ".original";
            if (File.Exists(backup))
            {
                if (File.ReadAllText(backup) == json) return;
                backup += "." + Guid.NewGuid().ToString("N");
            }
            File.Copy(path, backup, false);
        }
        private static PlayerSaveData DecodeProgress(string json)
        {
            if (!json.Contains("\"schemaVersion\"") || !json.Contains("\"completed\"")) throw new FormatException("Invalid progress file.");
            PlayerSaveData value;
            try { value = JsonUtility.FromJson<PlayerSaveData>(json); }
            catch (ArgumentException ex) { throw new FormatException("Invalid progress JSON.", ex); }
            if (value != null && value.schemaVersion > 3) throw new UnsupportedSaveVersionException();
            if (value == null || (value.schemaVersion < 1 || value.schemaVersion > 3)) throw new FormatException("Unsupported save version.");
            return value;
        }
        private static AccessibilitySettings DecodeSettings(string json)
        {
            if (!json.Contains("\"schemaVersion\"") || !json.Contains("\"voiceVolume\"")) throw new FormatException("Invalid settings file.");
            var value = JsonUtility.FromJson<AccessibilitySettings>(json);
            if (value == null || value.schemaVersion != 1) throw new FormatException("Unsupported settings version.");
            return value;
        }
        public bool SaveProgress()
        {
            if (ProgressReadOnly) { if (SaveFailed != null) SaveFailed(); return false; }
            return TrySave(() => progressStore.Save(Progress));
        }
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
