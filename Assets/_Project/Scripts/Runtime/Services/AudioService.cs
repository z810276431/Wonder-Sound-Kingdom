using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using WonderSound.Core;

namespace WonderSound
{
    public sealed class AudioService : MonoBehaviour
    {
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private AudioSource[] effects;
        private AudioSource cue;
        private AudioSource music;
        private int nextEffect;
        private AudioMixer mixer;
        private VoiceService voice;
        private AccessibilitySettings settings;
        private float duck = 1f;
        public AudioMixerGroup VoiceGroup { get; private set; }
        public event Action DeviceChanged;
        public void Initialize(AccessibilitySettings preferences)
        {
            settings = preferences;
            mixer = Resources.Load<AudioMixer>("WonderSoundMixer");
            if (mixer == null) throw new InvalidOperationException("WonderSoundMixer is missing.");
            VoiceGroup = Group("Voice");
            effects = new AudioSource[5];
            for (int i = 0; i < effects.Length; i++) effects[i] = Source(Group("Effects"));
            cue = Source(Group("Effects"));
            music = Source(Group("Music"));
            music.loop = true;
            music.clip = Clip("forest_music");
            music.Play();
            AudioSettings.OnAudioConfigurationChanged += OnDeviceChanged;
        }
        public void ConnectVoice(VoiceService service) { voice = service; }
        private AudioMixerGroup Group(string name)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(name);
            if (groups.Length == 0) throw new InvalidOperationException("Missing audio bus: " + name);
            return groups[0];
        }
        private AudioSource Source(AudioMixerGroup group)
        {
            AudioSource value = gameObject.AddComponent<AudioSource>();
            value.playOnAwake = false; value.outputAudioMixerGroup = group; value.spatialBlend = 0;
            return value;
        }
        private AudioClip Clip(string id)
        {
            AudioClip clip;
            if (!clips.TryGetValue(id, out clip)) { clip = Resources.Load<AudioClip>("Sounds/" + id); clips[id] = clip; }
            if (clip == null) Debug.LogError("Missing sound: " + id);
            return clip;
        }
        public void Apply(AccessibilitySettings preferences)
        {
            settings = preferences;
            mixer.SetFloat("VoiceVolume", Decibels(settings.voiceVolume));
            mixer.SetFloat("EffectsVolume", Decibels(settings.effectsVolume));
            mixer.SetFloat("MusicVolume", Decibels(settings.musicVolume));
        }
        private static float Decibels(float value) { return value <= 0 ? -80 : 20 * Mathf.Log10(value); }
        public void Effect(string id)
        {
            AudioSource source = effects[nextEffect++ % effects.Length];
            source.panStereo = 0; source.clip = Clip(id); source.Play();
        }
        public IEnumerator Cue(string id, float pan = 0)
        {
            cue.panStereo = settings.soundMode == SoundMode.Mono || !settings.directionalAudio ? 0 : Mathf.Clamp(pan, -0.75f, 0.75f);
            cue.clip = Clip(id); cue.Play();
            while (cue.isPlaying) yield return null;
        }
        public void StopCues() { if (cue != null) cue.Stop(); }
        public void PauseMusic(bool paused) { if (paused) music.Pause(); else music.UnPause(); }
        private void Update()
        {
            duck = Mathf.MoveTowards(duck, voice != null && voice.IsSpeaking ? 0.2f : 1f, Time.unscaledDeltaTime * 4);
            if (music != null) music.volume = duck;
        }
        private void OnDeviceChanged(bool changed)
        {
            if (!changed) return;
            music.Play();
            if (DeviceChanged != null) DeviceChanged();
        }
        private void OnDestroy() { AudioSettings.OnAudioConfigurationChanged -= OnDeviceChanged; }
    }
}
