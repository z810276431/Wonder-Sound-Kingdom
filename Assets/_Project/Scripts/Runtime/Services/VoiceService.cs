using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using WonderSound.Core;

namespace WonderSound
{
    [Serializable] public sealed class VoiceEntry { public string id; public string text; }
    [Serializable] public sealed class VoiceCatalog { public VoiceEntry[] entries; }
    public sealed class VoiceService : MonoBehaviour
    {
        private sealed class Prompt
        {
            public string[] keys;
            public Action completed;
            public bool critical;
        }
        private readonly Dictionary<string, string> words = new Dictionary<string, string>();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Queue<Prompt> queue = new Queue<Prompt>();
        private AudioSource source;
        private Coroutine playback;
        private Prompt current;
        private Prompt last;
        private bool paused;
        private string voiceId = "xiaoxiao";
        private float narrationSpeed = 1f;
        public string CurrentVoiceId { get { return voiceId; } }
        public bool IsSpeaking { get { return playback != null; } }
        public event Action<string> CaptionChanged;
        public event Action PlaybackCompleted;
        public void Initialize(AudioMixerGroup group)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = group;
            source.priority = 0;
            var catalog = Resources.Load<TextAsset>("VoiceCatalog");
            if (catalog == null) throw new InvalidOperationException("Voice catalog is missing.");
            foreach (VoiceEntry entry in JsonUtility.FromJson<VoiceCatalog>(catalog.text).entries) words.Add(entry.id, entry.text);
        }
        public void Apply(AccessibilitySettings settings)
        {
            narrationSpeed = settings.voiceSpeed;
            source.pitch = source.clip != null && source.clip.name.StartsWith("teach_", StringComparison.Ordinal) ? 1f : narrationSpeed;
            voiceId = IsVoiceAvailable(settings.voiceId) ? settings.voiceId : "huihui";
        }
        public bool IsVoiceAvailable(string id)
        {
            if (id == "huihui") return true;
            if (id != "xiaoxiao" && id != "xiaoyi" && id != "yunxi" && id != "doubao") return false;
            if (id == "doubao" && Resources.Load<TextAsset>("VoicePacks/doubao/provider") == null) return false;
            return Resources.Load<AudioClip>("VoicePacks/" + id + "/voice_preview") != null;
        }
        public string[] AvailableVoices()
        {
            var values = new List<string>();
            foreach (string id in new[] { "xiaoxiao", "xiaoyi", "yunxi", "huihui", "doubao" })
                if (IsVoiceAvailable(id)) values.Add(id);
            return values.ToArray();
        }
        public string Text(string key) { string text; return words.TryGetValue(key, out text) ? text : key; }
        public void Say(params string[] keys) { SayThen(null, keys); }
        public void SayThen(Action completed, params string[] keys)
        {
            Clear();
            queue.Enqueue(new Prompt { keys = keys, completed = completed });
            StartNext();
        }
        public void Enqueue(bool critical, Action completed, params string[] keys)
        {
            if (critical) Clear();
            queue.Enqueue(new Prompt { keys = keys, completed = completed, critical = critical });
            if (playback == null) StartNext();
        }
        public void Repeat()
        {
            Prompt repeat = current ?? last;
            if (repeat == null) return;
            // Preserve a current completion callback, but never replay side effects of finished prompts.
            Action callback = current != null ? current.completed : null;
            SayThen(callback, repeat.keys);
        }
        public void Pause() { paused = true; source.Pause(); }
        public void Resume() { paused = false; source.UnPause(); }
        public void Clear()
        {
            if (playback != null) StopCoroutine(playback);
            playback = null;
            current = null;
            queue.Clear();
            paused = false;
            if (source != null) source.Stop();
        }
        public void ClearScene() { Clear(); last = null; }
        private void StartNext()
        {
            if (queue.Count == 0) return;
            current = queue.Dequeue();
            playback = StartCoroutine(Play(current));
        }
        private IEnumerator Play(Prompt prompt)
        {
            // Yield once so playback receives its handle even for an empty/missing clip.
            yield return null;
            bool segmented = Array.Exists(prompt.keys, key => key.StartsWith("learn_", StringComparison.Ordinal) || key.StartsWith("teach_", StringComparison.Ordinal));
            if (!segmented)
            {
                string caption = "";
                foreach (string key in prompt.keys) caption += Text(key);
                if (CaptionChanged != null) CaptionChanged(caption);
            }
            foreach (string key in prompt.keys)
            {
                if (segmented && CaptionChanged != null) CaptionChanged(Text(key));
                AudioClip clip;
                string narration = key.StartsWith("teach_", StringComparison.Ordinal) ? "xiaoxiao" : voiceId;
                string clipKey = narration + "/" + key;
                if (!clips.TryGetValue(clipKey, out clip))
                {
                    clip = narration == "huihui" ? null : Resources.Load<AudioClip>("VoicePacks/" + narration + "/" + key);
                    if (clip == null) clip = Resources.Load<AudioClip>("Voice/" + key);
                    clips[clipKey] = clip;
                }
                if (clip == null) { Debug.LogError("Missing voice: " + key); continue; }
                source.clip = clip;
                source.pitch = key.StartsWith("teach_", StringComparison.Ordinal) ? 1f : narrationSpeed;
                source.Play();
                while (source.isPlaying || paused) yield return null;
            }
            last = new Prompt { keys = prompt.keys };
            current = null;
            playback = null;
            if (PlaybackCompleted != null) PlaybackCompleted();
            if (prompt.completed != null) prompt.completed();
            if (playback == null) StartNext();
        }
        private void OnDestroy() { Clear(); }
    }
}
