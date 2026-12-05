using System;
using UnityEngine;

namespace WonderSound
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        private static GameBootstrap instance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (instance != null || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "00_Bootstrap") return;
            var root = new GameObject("Wonder Sound Kingdom");
            instance = root.AddComponent<GameBootstrap>();
            DontDestroyOnLoad(root);
        }
        private void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = false;
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.06f, .1f, .1f); camera.orthographic = true;
            var content = Resources.Load<GameContent>("GameContent");
            if (content == null) throw new InvalidOperationException("Game content missing. Run Wonder Sound > Prepare Project in the editor.");
            var save = new SaveService(Application.persistentDataPath);
            var audio = gameObject.AddComponent<AudioService>(); audio.Initialize(save.Settings);
            var voice = gameObject.AddComponent<VoiceService>(); voice.Initialize(audio.VoiceGroup); voice.Apply(save.Settings);
            audio.ConnectVoice(voice);
            // Mixer parameters must be set after Awake, here in Start.
            audio.Apply(save.Settings);
            var input = gameObject.AddComponent<InputService>(); input.Initialize(save.Settings.bindingOverrides);
            var view = gameObject.AddComponent<GameView>(); view.Initialize(save.Settings);
            var updates = gameObject.AddComponent<UpdateService>();
            var flow = gameObject.AddComponent<GameFlowManager>(); flow.Initialize(input, voice, audio, save, view, content, updates);
            updates.AcknowledgeStartup(save, voice);
        }
    }
}
