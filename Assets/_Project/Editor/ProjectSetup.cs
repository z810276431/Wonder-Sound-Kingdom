using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using WonderSound.Core;

namespace WonderSound.Editor
{
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/00_Bootstrap.unity";
        static ProjectSetup() { EditorApplication.delayCall += Initialize; }
        private static void Initialize()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists("Assets/_Project/Resources/GameContent.asset") || !File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) Prepare();
        }
        [MenuItem("Wonder Sound/Prepare Project")]
        public static void Prepare()
        {
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui/package.json");
                if (package == null) throw new InvalidOperationException("Unity UI package has not finished resolving.");
                // Registry packages live in Library/PackageCache, not at their virtual Packages asset path.
                string essentials = Path.Combine(package.resolvedPath, "Package Resources/TMP Essential Resources.unitypackage");
                if (!File.Exists(essentials)) throw new FileNotFoundException("TextMeshPro Essential Resources package missing.", essentials);
                AssetDatabase.ImportPackage(essentials, false);
            }
            var content = AssetDatabase.LoadAssetAtPath<GameContent>("Assets/_Project/Resources/GameContent.asset");
            if (content == null)
            {
                content = ScriptableObject.CreateInstance<GameContent>();
                JsonUtility.FromJsonOverwrite(File.ReadAllText("Assets/_Project/Resources/Content.json"), content);
                foreach (var level in content.forestLevels) level.Validate();
                AssetDatabase.CreateAsset(content, "Assets/_Project/Resources/GameContent.asset");
            }
            JsonUtility.FromJsonOverwrite(File.ReadAllText("Assets/_Project/Resources/Content.json"), content);
            EditorUtility.SetDirty(content);
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/_Project/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorSceneManager.CloseScene(scene, true);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "WonderSound";
            PlayerSettings.productName = "奇妙声音王国";
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.bundleVersion = File.ReadAllText("VERSION").Trim();
            // The public PlayerSettings API does not expose activeInputHandler.
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var activeInput = playerSettings.FindProperty("activeInputHandler");
            if (activeInput != null && activeInput.intValue != 1) { activeInput.intValue = 1; playerSettings.ApplyModifiedProperties(); }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            ValidateAssets();
            Debug.Log("Wonder Sound Kingdom is ready. Open 00_Bootstrap and press Play.");
        }
        [MenuItem("Wonder Sound/Validate Content")]
        public static void ValidateAssets()
        {
            var content = Resources.Load<GameContent>("GameContent");
            if (content == null || content.forestLevels == null || content.forestLevels.Length != 5) throw new InvalidOperationException("Five forest levels are required.");
            foreach (var level in content.forestLevels) level.Validate();
            if (content.regions == null || content.regions.Length != 3) throw new InvalidOperationException("Three new regions are required.");
            foreach (var region in content.regions) region.Validate();
            if (content.storyWorkshop == null) throw new InvalidOperationException("Story workshop content missing.");
            content.storyWorkshop.Validate();
            if (content.lessons == null || content.lessons.Length != 15 || content.lexicon == null || content.lexicon.Length < 40) throw new InvalidOperationException("Advanced learning content missing.");
            foreach (var lesson in content.lessons) lesson.Validate(content.lexicon);
            var catalog = JsonUtility.FromJson<VoiceCatalog>(Resources.Load<TextAsset>("VoiceCatalog").text);
            ValidateWorkshopScenes(content.storyWorkshop.scenes);
            ValidateWorkshopCards(content.storyWorkshop.companions);
            ValidateWorkshopCards(content.storyWorkshop.sounds);
            foreach (string key in new[] { content.storyWorkshop.openingKey, content.storyWorkshop.endingKey })
                if (Resources.Load<AudioClip>("Voice/" + key) == null) throw new InvalidOperationException("Missing story workshop narration: " + key);
            foreach (var entry in catalog.entries)
                if (Resources.Load<AudioClip>("Voice/" + entry.id) == null) throw new InvalidOperationException("Missing voice asset: " + entry.id);
            foreach (string voice in new[] { "xiaoxiao", "xiaoyi", "yunxi" })
                foreach (var entry in catalog.entries)
                    if (Resources.Load<AudioClip>("VoicePacks/" + voice + "/" + entry.id) == null) throw new InvalidOperationException("Missing neural voice: " + voice + "/" + entry.id);
            var mixer = Resources.Load<AudioMixer>("WonderSoundMixer");
            foreach (string bus in new[] { "Voice", "Effects", "Music" })
                if (mixer == null || mixer.FindMatchingGroups(bus).Length != 1) throw new InvalidOperationException("Missing mixer group: " + bus);
            if (Resources.Load<Font>("Fonts/NotoSansSC-Regular") == null) throw new InvalidOperationException("Chinese font missing.");
        }
        private static void ValidateWorkshopScenes(StoryWorkshopSceneChoice[] choices)
        {
            foreach (StoryWorkshopSceneChoice choice in choices)
            {
                if (Resources.Load<AudioClip>("Voice/" + choice.speechKey) == null) throw new InvalidOperationException("Missing story workshop choice speech: " + choice.speechKey);
                if (Resources.Load<AudioClip>("Voice/" + choice.narrationKey) == null)
                    throw new InvalidOperationException("Missing story workshop scene narration: " + choice.narrationKey);
            }
        }
        private static void ValidateWorkshopCards(StoryWorkshopCardChoice[] choices)
        {
            foreach (StoryWorkshopCardChoice choice in choices)
            {
                if (Resources.Load<AudioClip>("Voice/" + choice.speechKey) == null) throw new InvalidOperationException("Missing story workshop choice speech: " + choice.speechKey);
                if (Resources.Load<AudioClip>("Sounds/" + choice.cue) == null)
                    throw new InvalidOperationException("Missing story workshop sound: " + choice.cue);
            }
        }
        [MenuItem("Wonder Sound/Build Windows")]
        public static void BuildWindows()
        {
            Prepare();
            string buildDirectory = Environment.GetEnvironmentVariable("WONDERSOUND_BUILD_OUTPUT");
            if (string.IsNullOrEmpty(buildDirectory)) buildDirectory = "Builds/Windows";
            Directory.CreateDirectory(buildDirectory);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = Path.Combine(buildDirectory, "WonderSoundKingdom.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            string output = Path.GetFullPath(buildDirectory);
            File.WriteAllText(Path.Combine(output, "WonderSoundKingdom.version"), PlayerSettings.bundleVersion + "\n");
            string updater = Path.GetFullPath("TestResults/UpdaterBuild/WonderSoundUpdater.exe");
            if (!File.Exists(updater)) throw new FileNotFoundException("Build the updater with Tools/Updater/Build.ps1 before building Windows.");
            Directory.CreateDirectory(Path.Combine(output, "UpdateTools"));
            File.Copy(updater, Path.Combine(output, "UpdateTools/WonderSoundUpdater.exe"), true);
            Debug.Log("Windows build ready: " + Path.Combine(buildDirectory, "WonderSoundKingdom.exe"));
        }
    }
}
