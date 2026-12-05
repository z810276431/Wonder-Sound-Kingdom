using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public enum KingdomScreen { Home, Story, ForestRegion, MusicVillage, Levels, Tutorial, Forest, Animal, Concert, Pause, Settings, VoiceChoices, Controls, Updates, Collection, Reward, Exit, RegionIntro, RegionLevels, RegionTutorial, RegionPlay, RegionMusic, RegionHelp, Ending, LearningIntro, LearningHub, LearningList, LearningLesson, LearningSettings, LearningPlay, LearningCandidates, LearningPad, LearningHelp, LearningFeedback, LearningReward, LearningRecords, LearningEnding }

    public sealed partial class GameFlowManager : MonoBehaviour
    {
        private InputService input;
        private VoiceService voice;
        private AudioService audioService;
        private SaveService save;
        private GameView view;
        private GameContent content;
        private UpdateService updates;
        private int storyChapter;
        private bool firstStory;
        private UpdateResult lastUpdate;
        private ForestSession forest;
        private AnimalSession animal;
        private MusicSession concert;
        private KingdomScreen screen;
        private string game = "";
        private List<MenuEntry> choices = new List<MenuEntry>();
        private int focus;
        private int levelIndex;
        private Coroutine guidance;
        private Action settingsBack;
        private bool visualSettings;
        private bool saveWarningShown;
        private bool saveWarningPending;
        private bool lastSaveSucceeded = true;
        private string rewardId;
        private bool rewardFresh;
        private bool petUnlocked;
        private bool animalSoundPlaying;
        private bool animalReady;
        public void Initialize(InputService inputService, VoiceService voiceService, AudioService audioService, SaveService saveService, GameView gameView, GameContent gameContent, UpdateService updateService)
        {
            input = inputService; voice = voiceService; this.audioService = audioService; save = saveService; view = gameView; content = gameContent; updates = updateService;
            input.Navigate += Navigate; input.Note += PlayNote;
            input.Letter += OnLearningLetter; input.LearningCommand += OnLearningInputCommand;
            input.Command += Command;
            input.GamepadConnectionChanged += GamepadChanged;
            input.BindingChanged += BindingChanged;
            voice.CaptionChanged += view.Caption;
            audioService.DeviceChanged += AudioChanged;
            save.SaveFailed += SaveFailed;
            view.MenuPointer += PointerMenu;
            view.CommandPointer += Command;
            view.DirectionPointer += Navigate; view.NotePointer += PlayNote;
            foreach (ForestLevelData level in content.forestLevels) level.Validate();
            foreach (RegionDefinition value in content.regions) value.Validate();
            foreach (LearningLesson lesson in content.lessons) lesson.Validate(content.lexicon);
            if (save.ProgressReadOnly || save.StartupSaveFailed) SaveFailed();
            if (!save.Progress.storyCompleted) { ShowStory(true); return; }
            ShowHome(false);
            if (screen == KingdomScreen.Ending || screen == KingdomScreen.LearningEnding) return;
            var intro = new List<string> { "welcome" };
            if (save.Recovered) intro.Add("save_recovered");
            if (save.Migrated) intro.Add("reg_migrated");
            intro.AddRange(choices[focus].speech);
            voice.Say(intro.ToArray());
        }
        private MenuEntry Entry(string label, string key, Action action, bool disabled = false)
        { return new MenuEntry(label, new[] { key }, action, null, disabled); }
        private void StopGuidance()
        {
            if (guidance != null) { StopCoroutine(guidance); guidance = null; }
            audioService.StopCues();
            regionBusy = false;
            animalSoundPlaying = false;
            if (forest != null) forest.EndListening();
        }
        private void Menu(KingdomScreen next, string title, string description, List<MenuEntry> entries, string hero = "forest", string announcement = null, int selected = 0)
        {
            StopGuidance(); voice.ClearScene(); screen = next;
            learningEchoPending = false;
            input.SetLearningMode(next == KingdomScreen.LearningPlay || next == KingdomScreen.LearningCandidates || next == KingdomScreen.LearningHelp || next == KingdomScreen.LearningPad);
            if (updates != null) updates.Cancel();
            input.SetMusicMode(false);
            input.RepeatDirections = true;
            choices = entries; focus = Mathf.Clamp(selected, 0, entries.Count - 1);
            view.Page(title, description, save.Progress.stars);
            view.ShowMenu(choices, focus); view.Hero(hero, save.Progress.selectedPet);
            if (announcement != null)
            {
                var words = new List<string> { announcement }; words.AddRange(choices[focus].speech); voice.Say(words.ToArray());
            }
        }
        private void ShowHome(bool speak = true)
        {
            game = "";
            if (save.Progress.KingdomComplete && !save.Progress.endingSeen) { ShowEnding(); return; }
            if (save.Progress.LearningComplete && !save.Progress.learningEndingSeen) { ShowLearningEnding(); return; }
            var entries = new List<MenuEntry>();
            if (!string.IsNullOrEmpty(save.Progress.activeGame)) entries.Add(Entry("继续上次的冒险", "continue", Continue));
            entries.Add(Entry("区域一 · 奇妙森林", "forest_region", ShowForestRegion));
            entries.Add(Entry("区域二 · 音乐村庄", "music_village", ShowMusicVillage));
            foreach (RegionDefinition value in content.regions)
            {
                string id = value.id;
                entries.Add(Entry(voice.Text(value.title).TrimEnd('。'), value.title, () => ShowRegion(id)));
            }
            entries.Add(Spoken("learn_enter", () => ShowLearningHub()));
            entries.Add(Entry("声音与无障碍设置", "settings", () => OpenSettings(() => ShowHome())));
            entries.Add(Entry("我的声音星星与伙伴", "collection", ShowCollection));
            entries.Add(Entry("再听王国的故事", "story_menu", () => ShowStory(false)));
            if (save.Progress.KingdomComplete) entries.Add(Spoken("reg_ending_menu", () => ShowEnding()));
            entries.Add(Entry("检查游戏更新", "update_menu", () => ShowUpdates()));
            entries.Add(Entry("退出游戏", "exit", ShowExit));
            Menu(KingdomScreen.Home, "听见一个奇妙的世界", "你好，小小探险家。五个声音区域，等你慢慢探索。", entries, "forest", speak ? "home" : null);
        }
        private void ShowStory(bool firstTime)
        {
            firstStory = firstTime; storyChapter = 0; StoryPage();
        }
        private void StoryPage()
        {
            bool last = storyChapter == 3;
            Menu(KingdomScreen.Story, "声音树的邀请", "第一次相遇，从一个故事开始。你随时可以重听或跳过。", new List<MenuEntry> {
                Entry(last ? "进入王国" : "听下一段故事", last ? "story_begin" : "story_next", () => { if (last) FinishStory(); else { storyChapter++; StoryPage(); } }),
                Entry("跳过故事，进入王国", "story_skip", FinishStory)
            });
            view.Story(voice.Text("story_" + storyChapter), storyChapter, 4);
            SpeakStory();
        }
        private void SpeakStory()
        {
            if (storyChapter == 0 && firstStory) voice.Say("story_intro", "story_0", "story_next");
            else voice.Say("story_" + storyChapter, storyChapter == 3 ? "story_begin" : "story_next");
        }
        private void FinishStory()
        {
            save.Progress.storyCompleted = true; save.SaveProgress(); ShowHome();
        }
        private void ShowForestRegion()
        {
            var entries = new List<MenuEntry>();
            if (save.Progress.forestInProgress) entries.Add(Spoken("reg_continue_forest", () => StartForest(save.Progress.activeLevel, true)));
            if (save.Progress.animalInProgress) entries.Add(Spoken("reg_continue_animal", () => StartAnimal(true)));
            entries.Add(Entry("森林寻宝", "forest", ShowLevels));
            entries.Add(Entry("猜猜我是谁", "animal", () => StartAnimal(false)));
            entries.Add(Spoken("learn_adventure", () => ShowLearningList("forest")));
            entries.Add(Entry("返回王国", "back", () => ShowHome()));
            Menu(KingdomScreen.ForestRegion, "区域一 · 奇妙森林", "跟随回声寻找宝石，听听动物朋友的问候。", entries, "forest", "forest_region_intro");
        }
        private void ShowMusicVillage()
        {
            var entries = new List<MenuEntry>();
            if (save.Progress.concertInProgress) entries.Add(Spoken("reg_continue_concert", () => StartConcert(true)));
            entries.Add(Entry("开始八音旋律挑战", "concert", () => StartConcert(false)));
            entries.Add(Spoken("learn_adventure", () => ShowLearningList("music")));
            entries.Add(Entry("返回王国", "back", () => ShowHome()));
            Menu(KingdomScreen.MusicVillage, "区域二 · 音乐村庄", "1 哆 · 2 瑞 · 3 咪 · 4 发 · 5 嗦 · 6 啦 · 7 西 · 8 高音哆", entries, "concert", "music_village_intro");
        }
        private void ShowLevels()
        {
            var entries = new List<MenuEntry>();
            for (int i = 0; i < content.forestLevels.Length; i++)
            {
                int level = i;
                bool locked = i > 0 && !save.Progress.completed.Contains(content.forestLevels[i - 1].id);
                bool done = save.Progress.completed.Contains(content.forestLevels[i].id);
                entries.Add(new MenuEntry(content.forestLevels[i].title + (locked ? "  · 待解锁" : done ? "  · 已收藏" : ""), locked ? new[] { "level_" + i, "locked" } : new[] { "level_" + i }, () => StartForest(level, false), null, locked));
            }
            entries.Add(Entry("返回王国", "back", () => ShowHome()));
            Menu(KingdomScreen.Levels, "森林寻宝", "五段温柔的旅程。没有倒计时，每一步都可以慢慢来。", entries, "forest", "level_select");
        }
        private void Continue()
        {
            if (save.Progress.activeGame == "forest") StartForest(save.Progress.activeLevel, true);
            else if (save.Progress.activeGame == "animal") StartAnimal(true);
            else if (save.Progress.activeGame == "concert") StartConcert(true);
            else if (PlayerSaveData.IsRegion(save.Progress.activeGame))
            {
                string id = save.Progress.activeGame; region = Array.Find(content.regions, value => value.id == id);
                StartRegionLevel(save.Progress.Region(id).level, true);
            }
            else if (save.Progress.activeGame == "learning") StartLearning(save.Progress.activeLesson, true, false);
            else voice.Say("no_continue");
        }
        private void StartForest(int index, bool restoring)
        {
            levelIndex = index; game = "forest";
            forest = new ForestSession(content.forestLevels[index]);
            bool restored = restoring && forest.Restore(new GridPoint(save.Progress.playerX, save.Progress.playerY), save.Progress.moves);
            if (!restored && !save.Progress.tutorialComplete)
            {
                forest.BeginTutorial();
                Menu(KingdomScreen.Tutorial, "小兔米米的第一堂课", "先认识声音，再出发。想再听一遍，随时按 R。", new List<MenuEntry> { Entry("我准备好了，开始探索", "begin", () => BeginForest(false)), Entry("返回关卡选择", "back", ShowLevels) }, "forest", "forest_tutorial");
            }
            else BeginForest(restored);
        }
        private void BeginForest(bool restored)
        {
            StopGuidance(); voice.ClearScene(); forest.Start();
            save.Progress.tutorialComplete = true; screen = KingdomScreen.Forest; game = "forest";
            DrawForest(); Checkpoint();
            voice.Say(restored ? "forest_resumed" : "forest_ready");
        }
        private void DrawForest()
        {
            view.Page(content.forestLevels[levelIndex].title, "找到闪闪发光的森林宝石。听声音，也相信自己的每一次尝试。", save.Progress.stars);
            view.Forest(forest, save.Progress.selectedPet); input.SetMusicMode(false); input.RepeatDirections = true;
        }
        private void MoveForest(Vector2 direction)
        {
            int oldDistance = PathFinder.Find(forest.Level, forest.Position, forest.Level.treasure).Count;
            MoveResult result = forest.Move(new GridPoint((int)direction.x, (int)direction.y));
            if (result == MoveResult.Ignored) return;
            if (result == MoveResult.Blocked) { audioService.Effect("blocked"); voice.Say("blocked"); return; }
            audioService.Effect("step"); DrawForest();
            if (result == MoveResult.TreasureFound)
            {
                if (forest.ClaimReward()) { GrantReward(forest.Level.id); forest.Finish(); }
                return;
            }
            Checkpoint();
            int distance = PathFinder.Find(forest.Level, forest.Position, forest.Level.treasure).Count;
            string directionKey = direction.x < 0 ? "left" : direction.x > 0 ? "right" : direction.y > 0 ? "up" : "down";
            voice.Say("moved_" + directionKey, distance <= 2 ? "near" : distance < oldDistance ? "closer" : "farther");
        }
        private void ListenForest()
        {
            StopGuidance(); voice.Clear();
            List<GridPoint> path = forest.Listen();
            if (path == null || path.Count == 0) { forest.EndListening(); return; }
            string direction = PathFinder.DirectionKey(forest.Position, path[0]);
            guidance = StartCoroutine(ForestHint(direction, path.Count));
        }
        private IEnumerator ForestHint(string direction, int distance)
        {
            yield return audioService.Cue(direction, direction == "left" ? -.75f : direction == "right" ? .75f : 0);
            guidance = null;
            voice.SayThen(() => forest.EndListening(), direction, "distance", "n" + distance, "steps");
        }
        private void Position()
        {
            StopGuidance(); voice.Say("position", "n" + (forest.Position.x + 1), "column", "n" + (forest.Position.y + 1), "row");
        }
        private void StartAnimal(bool restoring)
        {
            game = "animal";
            animal = new AnimalSession(content.animalAnswers, restoring ? save.Progress.animalRound : 0);
            AnimalPage(); Checkpoint();
            voice.SayThen(AnimalSound, "animal_intro", "round", "n" + (animal.Round + 1), "round_end");
        }
        private void AnimalPage()
        {
            var entries = new List<MenuEntry>();
            foreach (string id in new[] { "bird", "frog", "owl" })
            { string animalId = id; entries.Add(Entry(voice.Text(id), id, () => ChooseAnimal(animalId))); }
            entries.Add(Entry("再听一次叫声  L", "control_listen", AnimalSound));
            entries.Add(Entry("暂停冒险", "paused", Pause));
            Menu(KingdomScreen.Animal, "猜猜我是谁", "第 " + (animal.Round + 1) + " 位动物朋友 · 听一听，谁在和你打招呼？", entries, "animal");
            animalReady = false;
        }
        private void AnimalSound()
        {
            StopGuidance(); voice.Clear();
            guidance = StartCoroutine(PlayAnimal());
        }
        private IEnumerator PlayAnimal()
        {
            animalSoundPlaying = true;
            yield return audioService.Cue(animal.Answer);
            animalSoundPlaying = false; animalReady = true; guidance = null;
            voice.Say(choices[focus].speech);
        }
        private void ChooseAnimal(string answer)
        {
            if (animalSoundPlaying || !animalReady) return;
            if (!animal.Choose(answer))
            { animalReady = false; audioService.Effect("retry"); voice.SayThen(AnimalSound, "animal_retry"); return; }
            audioService.Effect("correct");
            if (animal.Finished) { GrantReward("animal"); return; }
            AnimalPage(); Checkpoint();
            voice.SayThen(AnimalSound, "animal_correct", "round", "n" + (animal.Round + 1), "round_end");
        }
        private void StartConcert(bool restoring)
        {
            game = "concert";
            var melodies = new int[content.melodies.Length][];
            for (int i = 0; i < melodies.Length; i++) melodies[i] = content.melodies[i].notes;
            concert = new MusicSession(melodies, restoring ? save.Progress.concertRound : 0);
            StopGuidance(); voice.ClearScene(); screen = KingdomScreen.Concert; DrawConcert(); Checkpoint();
            voice.SayThen(PlayMelody, "concert_intro");
        }
        private void DrawConcert(int activeNote = -1)
        {
            view.Page("音乐村庄 · 八音旋律", "数字一到八，奏响你的旋律。没有倒计时，每个音都可以慢慢听。", save.Progress.stars, "奇妙声音王国  /  区域二 · 音乐村庄");
            view.Concert(concert, activeNote); input.SetMusicMode(true); input.RepeatDirections = false;
        }
        private void PlayMelody()
        {
            StopGuidance(); voice.Clear(); concert.BeginListening();
            guidance = StartCoroutine(Melody());
        }
        private IEnumerator Melody()
        {
            bool spoken = false;
            voice.SayThen(() => spoken = true, "round", "n" + (concert.Round + 1), "round_end");
            while (!spoken) yield return null;
            foreach (int note in concert.Sequence)
            {
                if (screen == KingdomScreen.RegionMusic) DrawRegionConcert(note); else DrawConcert(note);
                yield return audioService.Cue("note_" + note);
                bool named = false;
                voice.SayThen(() => named = true, "note_" + note);
                while (!named) yield return null;
                yield return new WaitForSecondsRealtime(.2f);
            }
            if (screen == KingdomScreen.RegionMusic) DrawRegionConcert(); else DrawConcert();
            guidance = null;
            voice.SayThen(() => concert.EndListening(), "your_turn");
        }
        private void PlayNote(int note)
        {
            if (screen == KingdomScreen.RegionMusic && concert != null && !input.IsRebinding) { PlayRegionNote(note); return; }
            if (screen != KingdomScreen.Concert || concert == null || input.IsRebinding) return;
            NoteResult result = concert.Play(note);
            if (result == NoteResult.Ignored) return;
            audioService.Effect("note_" + note); DrawConcert(note);
            if (result == NoteResult.Finished) { GrantReward("concert"); return; }
            if (result == NoteResult.RoundComplete)
            {
                Checkpoint(); voice.SayThen(PlayMelody, "concert_correct");
            }
            else if (result == NoteResult.TryAgain) voice.Say("concert_retry");
        }
        private void GrantReward(string id)
        {
            StopGuidance();
            rewardId = id;
            int before = save.Progress.stars;
            rewardFresh = save.Progress.Award(id);
            petUnlocked = before < 9 && save.Progress.stars >= 9;
            if (id.StartsWith("forest-")) save.Progress.forestInProgress = false;
            if (id == "animal") save.Progress.animalInProgress = false;
            if (id == "concert") save.Progress.concertInProgress = false;
            save.Progress.activeGame = ""; lastSaveSucceeded = save.SaveProgress();
            RewardPage();
            audioService.Effect("reward");
            var words = new List<string> { id == "animal" ? "reward_animal" : id == "concert" ? "reward_concert" : IsRegionalReward(id) ? "reg_complete" : "found", rewardFresh ? "reward_new" : "reward_again" };
            if (petUnlocked) words.Add("pet_unlock");
            if (id == "forest-5") words.Add("all_complete");
            if (IsRegionalReward(id) && save.Progress.RegionComplete(region.id)) { words.Add("reg_leaf"); words.Add(region.leaf); words.Add(region.medal); }
            if (lastSaveSucceeded) words.Add("reg_saved");
            words.AddRange(choices[focus].speech);
            voice.Say(words.ToArray());
        }
        private static bool IsRegionalReward(string id) { return id != null && (id.StartsWith("ocean-") || id.StartsWith("castle-") || id.StartsWith("friendship-")); }
        private void RewardPage()
        {
            var entries = new List<MenuEntry>();
            if (IsRegionalReward(rewardId) && regionalIndex < 4) entries.Add(Spoken("reg_next", () => StartRegionLevel(regionalIndex + 1, false)));
            if (rewardId.StartsWith("forest-") && levelIndex < content.forestLevels.Length - 1) entries.Add(Entry("下一段森林旅程", "next", () => StartForest(levelIndex + 1, false)));
            entries.Add(Entry("再玩一次", "replay", () => { if (rewardId == "animal") StartAnimal(false); else if (rewardId == "concert") StartConcert(false); else if (IsRegionalReward(rewardId)) StartRegionLevel(regionalIndex, false); else StartForest(levelIndex, false); }));
            if (IsRegionalReward(rewardId)) entries.Add(Spoken("reg_back", ShowRegionLevels));
            entries.Add(Entry("返回奇妙王国", "home_return", () => ShowHome()));
            Menu(KingdomScreen.Reward, rewardFresh ? "又收获了一份勇气！" : "每一次探索，都值得开心", rewardFresh ? "+ 3 颗声音星星 · " + (lastSaveSucceeded ? "发现已保存" : "暂未保存，请重试") : "这份发现已在收藏里，欢迎再次探索。", entries, "collection");
        }
        private void Checkpoint()
        {
            if (game == "learning") { SaveLearning(); return; }
            if (PlayerSaveData.IsRegion(game)) { SaveRegional(); return; }
            save.Progress.activeGame = game;
            if (game == "forest" && forest != null)
            {
                save.Progress.forestInProgress = true;
                save.Progress.activeLevel = levelIndex; save.Progress.playerX = forest.Position.x; save.Progress.playerY = forest.Position.y; save.Progress.moves = forest.Moves;
            }
            else if (game == "animal" && animal != null && !animal.Finished) { save.Progress.animalInProgress = true; save.Progress.animalRound = animal.Round; }
            else if (game == "concert" && concert != null && !concert.Finished) { save.Progress.concertInProgress = true; save.Progress.concertRound = concert.Round; }
            lastSaveSucceeded = save.SaveProgress();
        }
        private void Pause()
        {
            if (screen != KingdomScreen.Forest && screen != KingdomScreen.Animal && screen != KingdomScreen.Concert && !RegionalScreen && screen != KingdomScreen.RegionHelp && !LearningScreen && screen != KingdomScreen.LearningFeedback) return;
            learningEchoPending = false;
            if (game == "learning" && learning != null) learning.Suspended = true;
            StopGuidance();
            if (PlayerSaveData.IsRegion(game) && regional != null) { regional.Suspended = false; regional.CoverCards(); regional.ClearInput(); regional.Suspended = true; }
            if (forest != null && game == "forest") forest.Pause();
            Checkpoint(); PausePage();
        }
        private void PausePage()
        {
            Menu(KingdomScreen.Pause, "在王国里，歇一会儿", (lastSaveSucceeded ? "进度已经记好。准备好时，我们再一起出发。" : "本次进度暂未保存成功，请检查存储空间。"), new List<MenuEntry> {
                Entry("继续冒险", "resume", ResumeGame),
                Entry("声音与无障碍设置", "settings", () => OpenSettings(PausePage)),
                Entry(game == "learning" ? "保存并返回进阶任务" : PlayerSaveData.IsRegion(game) ? "保存并返回本区" : "保存并返回王国", PlayerSaveData.IsRegion(game) ? "reg_back" : "menu", () => { if (game == "learning") ShowLearningList(learningFilter); else if (PlayerSaveData.IsRegion(game)) ShowRegionLevels(); else ShowHome(); }),
                Entry("保存并退出游戏", "yes_exit", ShowExit)
            }, "forest", "paused");
        }
        private void ResumeGame()
        {
            if (game == "learning") { learning.Suspended = false; if (learning.Finished) FinishLearning(); else DrawLearning(true); return; }
            if (PlayerSaveData.IsRegion(game))
            {
                regional.Suspended = false;
                if (regionTutorial) RegionTutorial(); else DrawRegion(true);
                return;
            }
            if (game == "forest") { forest.Resume(); BeginForest(true); }
            else if (game == "animal") { AnimalPage(); voice.SayThen(AnimalSound, "resume"); }
            else if (game == "concert") { screen = KingdomScreen.Concert; DrawConcert(); PlayMelody(); }
        }
        private void OpenSettings(Action back) { settingsBack = back; visualSettings = false; SettingsPage(0, true); }
        private MenuEntry Setting(string title, string key, string value, string valueKey, Action<int> adjust)
        { return new MenuEntry(title + "  ·  " + value, new[] { key, valueKey }, () => adjust(1), adjust); }
        private void SettingsPage(int selected = 0, bool announce = false)
        {
            AccessibilitySettings s = save.Settings;
            var entries = new List<MenuEntry>();
            if (!visualSettings)
            {
                string[] modes = { "耳机", "立体声扬声器", "单声道" }, modeKeys = { "headphones", "speakers", "mono" };
                entries.Add(Setting("声音输出", "sound_mode", modes[(int)s.soundMode], modeKeys[(int)s.soundMode], step => ChangeSetting(() => s.soundMode = (SoundMode)(((int)s.soundMode + step + 3) % 3))));
                entries.Add(Entry("配音音色 · " + voice.Text("voice_" + save.Settings.voiceId).TrimEnd('。'), "voice_choices", ShowVoices));
                entries.Add(Setting("语音音量", "voice_volume", Percent(s.voiceVolume), VolumeKey(s.voiceVolume), step => ChangeSetting(() => s.voiceVolume = Mathf.Clamp(Mathf.Round(s.voiceVolume * 10 + step) / 10f, .2f, 1f))));
                entries.Add(Setting("音效音量", "effects_volume", Percent(s.effectsVolume), VolumeKey(s.effectsVolume), step => ChangeSetting(() => s.effectsVolume = Mathf.Clamp01(Mathf.Round(s.effectsVolume * 10 + step) / 10f))));
                entries.Add(Setting("音乐音量", "music_volume", Percent(s.musicVolume), VolumeKey(s.musicVolume), step => ChangeSetting(() => s.musicVolume = Mathf.Clamp01(Mathf.Round(s.musicVolume * 20 + step) / 20f))));
                entries.Add(Setting("语音速度", "voice_speed", s.voiceSpeed < 1 ? "慢速" : s.voiceSpeed > 1 ? "稍快" : "正常", s.voiceSpeed < 1 ? "speed_slow" : s.voiceSpeed > 1 ? "speed_fast" : "speed_normal", step => ChangeSetting(() => s.voiceSpeed = Cycle(s.voiceSpeed, new[] { .8f, 1f, 1.2f }, step))));
                entries.Add(Entry("测试左右方向声音", "calibrate", Calibrate));
                entries.Add(Entry("显示与操作设置", "visual_settings", () => { visualSettings = true; SettingsPage(0, true); }));
            }
            else
            {
                entries.Add(Setting("游玩模式", "blind_mode", s.blindMode ? "全语音" : "低视力辅助", s.blindMode ? "blind_on" : "blind_off", step => ChangeSetting(() => { s.blindMode = !s.blindMode; if (!s.blindMode) { s.highContrast = true; s.largeText = true; } })));
                entries.Add(Setting("高对比度", "contrast", s.highContrast ? "开" : "关", s.highContrast ? "on" : "off", step => ChangeSetting(() => s.highContrast = !s.highContrast)));
                entries.Add(Setting("加大文字", "large_text", s.largeText ? "开" : "关", s.largeText ? "on" : "off", step => ChangeSetting(() => s.largeText = !s.largeText)));
                entries.Add(Setting("左右声像", "directional", s.directionalAudio ? "开" : "关", s.directionalAudio ? "on" : "off", step => ChangeSetting(() => s.directionalAudio = !s.directionalAudio)));
                entries.Add(Setting("画面亮度", "brightness", s.brightness < 1 ? "柔和" : s.brightness > 1 ? "明亮" : "标准", s.brightness < 1 ? "brightness_low" : s.brightness > 1 ? "brightness_high" : "brightness_normal", step => ChangeSetting(() => s.brightness = Cycle(s.brightness, new[] { .75f, 1f, 1.15f }, step))));
                entries.Add(Entry("重新设置按键", "controls", ShowControls));
                entries.Add(Entry("声音设置", "sound_settings", () => { visualSettings = false; SettingsPage(0, true); }));
            }
            entries.Add(Entry("返回", "back", () => settingsBack()));
            Menu(KingdomScreen.Settings, visualSettings ? "让画面和操作更适合你" : "找到最舒服的声音", "上、下选择设置，左、右调整。设置会自动保存。", entries, "forest", announce ? "settings_help" : null, selected);
        }
        private void ShowVoices()
        {
            var entries = new List<MenuEntry>();
            foreach (string id in voice.AvailableVoices())
            {
                string selected = id;
                entries.Add(Entry(voice.Text("voice_" + id).TrimEnd('。') + (save.Settings.voiceId == id ? " · 使用中" : ""), "voice_" + id, () => SelectVoice(selected)));
            }
            if (!voice.IsVoiceAvailable("doubao")) entries.Add(Entry("豆包官方音色 · 待安装", "voice_doubao_missing", () => voice.Say("voice_doubao_missing")));
            entries.Add(Entry("返回声音设置", "back", () => SettingsPage(1, true)));
            Menu(KingdomScreen.VoiceChoices, "挑一个喜欢的声音伙伴", "晓晓 · 温柔女声  /  晓伊 · 活泼女声  /  云希 · 解说男声", entries, "forest", "voice_choices_intro");
        }
        private void SelectVoice(string id)
        {
            save.Settings.voiceId = id; save.SaveSettings(); voice.Apply(save.Settings); ShowVoices();
            voice.Say("voice_" + id, "voice_preview");
        }
        private void ShowUpdates(bool announce = true)
        {
            string description = "当前版本 " + Application.version + " · 手动检查更新，进度保留在本机。";
            if (lastUpdate != null && lastUpdate.status == UpdateStatus.Available) description = "发现新版本 " + lastUpdate.version + " · 下载完整 Windows 游戏包后解压到新文件夹。";
            Menu(KingdomScreen.Updates, "让王国继续长大", description, new List<MenuEntry> {
                Entry("检查新版本", "update_check", CheckUpdates),
                Entry("打开官方更新页面", "update_open", OpenUpdatePage),
                Entry("返回王国", "back", () => ShowHome())
            }, "forest", announce ? "update_intro" : null);
        }
        private void CheckUpdates()
        {
            voice.Say("update_checking");
            updates.Check(result => {
                if (screen != KingdomScreen.Updates) return;
                lastUpdate = result; ShowUpdates(false);
                voice.Say(result.status == UpdateStatus.Available ? "update_available" : result.status == UpdateStatus.Current ? "update_latest" :
                    result.status == UpdateStatus.Unavailable ? "update_unavailable" : result.status == UpdateStatus.Invalid ? "update_invalid" : "update_network_error");
            });
        }
        private void OpenUpdatePage()
        {
            string page = lastUpdate != null && UpdatePolicy.IsOfficialReleaseUrl(lastUpdate.page) ? lastUpdate.page : UpdatePolicy.ReleasesPage;
            Application.OpenURL(page); voice.Say("update_opened");
        }
        private static string Percent(float value) { return Mathf.RoundToInt(value * 100) + "%"; }
        private static string VolumeKey(float value) { return "volume_" + Mathf.RoundToInt(value * 100); }
        private static float Cycle(float value, float[] options, int step)
        { int closest = 0; for (int i = 0; i < options.Length; i++) if (Mathf.Abs(options[i] - value) < Mathf.Abs(options[closest] - value)) closest = i; return options[(closest + step + options.Length) % options.Length]; }
        private void ChangeSetting(Action change)
        {
            int selected = focus; change(); save.Settings.Normalize(); save.SaveSettings();
            audioService.Apply(save.Settings); voice.Apply(save.Settings); SettingsPage(selected);
            voice.Say(choices[focus].speech);
        }
        private void Calibrate()
        { StopGuidance(); guidance = StartCoroutine(Calibration()); }
        private IEnumerator Calibration()
        {
            bool finished = false;
            voice.SayThen(() => finished = true, "calibration_intro"); while (!finished) yield return null;
            yield return audioService.Cue("left", -.75f);
            finished = false;
            voice.SayThen(() => finished = true, "calibration_right"); while (!finished) yield return null;
            yield return audioService.Cue("right", .75f);
            guidance = null;
            voice.Say("calibration_end");
        }
        private void ShowControls()
        {
            var entries = new List<MenuEntry>();
            foreach (string action in new[] { "Listen", "Repeat", "Help", "Interact" })
            {
                string name = action; string key = "control_" + action.ToLowerInvariant();
                entries.Add(Entry(voice.Text(key), key, () => { voice.Say("rebind_wait"); input.Rebind(name); }));
            }
            entries.Add(Entry("移动方向按键设置", "control_directions", () => ShowMoreControls(true)));
            entries.Add(Entry("确认与返回按键设置", "control_commands", () => ShowMoreControls(false)));
            entries.Add(Entry("恢复默认按键", "control_reset", () => { save.Settings.bindingOverrides = input.ResetBindings(); save.SaveSettings(); voice.Say("reset_done"); }));
            entries.Add(Entry("返回设置", "back", () => SettingsPage(5, true)));
            Menu(KingdomScreen.Controls, "用你喜欢的方式操作", "可添加键盘按键或手柄按钮。默认按键始终可用。", entries, "forest", "rebind_intro");
        }
        private void ShowMoreControls(bool directions)
        {
            var entries = new List<MenuEntry>();
            foreach (string action in directions ? new[] { "Up", "Down", "Left", "Right" } : new[] { "Confirm", "Cancel", "Pause" })
            {
                string name = action; string key = "control_" + action.ToLowerInvariant();
                entries.Add(Entry(voice.Text(key), key, () => { voice.Say("rebind_wait"); input.Rebind(name); }));
            }
            entries.Add(Entry("返回按键设置", "back", ShowControls));
            Menu(KingdomScreen.Controls, directions ? "移动方向按键" : "确认与返回按键", "按下想使用的新按键。默认导航始终保留。", entries, "forest", "rebind_intro");
        }
        private void BindingChanged(string key, string overrides)
        {
            if (overrides != null) { save.Settings.bindingOverrides = overrides; save.SaveSettings(); }
            voice.Say(key);
        }
        private void ShowCollection()
        {
            bool owlLocked = save.Progress.stars < 9;
            var entries = new List<MenuEntry> {
                Entry("小兔米米" + (save.Progress.selectedPet == "rabbit" ? "  · 正在陪伴" : ""), "pet_rabbit", () => SelectPet("rabbit")),
                Entry("猫头鹰咕咕" + (owlLocked ? "  · 需要 9 颗星星" : save.Progress.selectedPet == "owl" ? "  · 正在陪伴" : ""), owlLocked ? "pet_locked" : "pet_owl", () => SelectPet("owl"), owlLocked),
                Entry("返回王国", "back", () => ShowHome())
            };
            foreach (RegionDefinition value in content.regions)
            {
                RegionDefinition item = value; int count = 0;
                foreach (RegionLevel level in item.levels) if (save.Progress.completed.Contains(level.id)) count++;
                int done = count;
                entries.Insert(entries.Count - 1, new MenuEntry(voice.Text(item.title).TrimEnd('。') + " · " + done + "/5" + (done == 5 ? " · 已得纪念章" : ""),
                    new[] { item.title, "reg_progress", "n" + done }, () => { if (done == 5) voice.Say(item.leaf, item.medal); else voice.Say(item.title, "reg_progress", "n" + done); }));
            }
            if (save.Progress.RegionComplete("forest")) entries.Insert(entries.Count - 1, Spoken("reg_forest_leaf", () => voice.Say("reg_forest_leaf")));
            if (save.Progress.RegionComplete("concert")) entries.Insert(entries.Count - 1, Spoken("reg_music_leaf", () => voice.Say("reg_music_leaf")));
            entries.Insert(entries.Count - 1, Spoken("learn_records", ShowLearningRecords));
            if (save.Progress.LearningComplete) entries.Insert(entries.Count - 1, Spoken("learn_medal", () => voice.Say("learn_medal")));
            Menu(KingdomScreen.Collection, "每一份勇气，都闪闪发光", "已收藏 " + save.Progress.completed.Count + " 份发现  ·  " + save.Progress.stars + " 颗声音星星", entries, "collection");
            voice.Say("collection_intro", "stars", "n" + save.Progress.stars, "stars_end", "pet_rabbit");
        }
        private void SelectPet(string pet)
        {
            save.Progress.selectedPet = pet; save.SaveProgress(); ShowCollection(); voice.Say("pet_selected");
        }
        private void ShowExit()
        {
            Action back = screen == KingdomScreen.Pause ? (Action)PausePage : () => ShowHome();
            Menu(KingdomScreen.Exit, "下次，再来听森林的故事", "你的发现会留在王国里，等你回来。", new List<MenuEntry> {
                Entry("继续留在王国", "no_exit", back), Entry("保存并退出游戏", "yes_exit", Quit)
            }, "forest", "exit_question");
        }
        private void Quit()
        {
            bool progressSaved = save.SaveProgress();
            bool settingsSaved = save.SaveSettings();
            if (!progressSaved || !settingsSaved)
            {
                Action back = choices[0].activate;
                Menu(KingdomScreen.Exit, "这次的发现还没有保存好", "你可以继续游戏，或选择这次暂不保存就离开。", new List<MenuEntry> {
                    Entry("继续留在王国", "no_exit", back), Entry("仍然退出游戏", "exit_without_save", Shutdown)
                }, "forest", "save_failed");
                saveWarningPending = false;
                return;
            }
            Shutdown();
        }
        private void Shutdown()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void PointerMenu(int index, bool activate)
        {
            if (input.IsRebinding) return;
            if (regionBusy || screen == KingdomScreen.RegionMusic || (screen == KingdomScreen.RegionPlay && regional.Level.task == RegionTask.Map)) return;
            if (index < 0 || index >= choices.Count) return;
            focus = index; view.Focus(focus);
            if (activate) Activate(); else voice.Say(choices[focus].speech);
        }
        private void Navigate(Vector2 direction)
        {
            if (input.IsRebinding) return;
            if (NavigateLearning(direction)) return;
            if (screen == KingdomScreen.RegionMusic || (RegionalScreen && regionBusy)) return;
            if (screen == KingdomScreen.RegionPlay && regional.Level.task == RegionTask.Map) { MoveRegion(direction); return; }
            if ((RegionalScreen || screen == KingdomScreen.RegionHelp) && direction.x != 0) return;
            if (screen == KingdomScreen.Forest) { MoveForest(direction); return; }
            if (screen == KingdomScreen.Concert) return;
            if (choices.Count == 0) return;
            if (screen == KingdomScreen.Animal && (animalSoundPlaying || !animalReady)) return;
            StopGuidance();
            if (direction.x != 0 && choices[focus].adjust != null) { choices[focus].adjust((int)direction.x); return; }
            int step = direction.y > 0 ? -1 : direction.y < 0 ? 1 : direction.x > 0 ? 1 : -1;
            focus = (focus + step + choices.Count) % choices.Count;
            view.Focus(focus); audioService.Effect("focus"); voice.Say(choices[focus].speech);
        }
        private void Activate()
        {
            if (choices.Count == 0 || regionBusy) return;
            MenuEntry entry = choices[focus];
            if (entry.disabled) { audioService.Effect("blocked"); voice.Say(entry.speech); return; }
            audioService.Effect("confirm"); entry.activate();
        }
        private void Command(GameCommand command)
        {
            if (input.IsRebinding) return;
            if (HandleLearningCommand(command)) return;
            if (HandleRegionCommand(command)) return;
            if (command == GameCommand.Repeat)
            {
                if (screen == KingdomScreen.Story) { SpeakStory(); return; }
                if (screen == KingdomScreen.Forest && forest.State == ForestState.Listening) ListenForest();
                else if (screen == KingdomScreen.Concert && concert.Listening && guidance != null) PlayMelody();
                else if (screen == KingdomScreen.Animal && animalSoundPlaying) AnimalSound();
                else if (screen == KingdomScreen.Settings && guidance != null) Calibrate();
                else voice.Repeat();
                return;
            }
            if (command == GameCommand.Help)
            {
                StopGuidance();
                if (screen == KingdomScreen.Story) { voice.Say("story_help"); return; }
                if (screen == KingdomScreen.Updates) { voice.Say("update_help"); return; }
                if (screen == KingdomScreen.Concert) { concert.BeginListening(); voice.SayThen(PlayMelody, "help_concert"); }
                else if (screen == KingdomScreen.Animal) { animalReady = false; voice.SayThen(AnimalSound, "help_animal"); }
                else voice.Say(screen == KingdomScreen.Forest ? "help_forest" : screen == KingdomScreen.Settings ? "settings_help" : "help_menu");
                return;
            }
            if (command == GameCommand.Cancel || command == GameCommand.Pause)
            {
                if (screen == KingdomScreen.Story) FinishStory();
                else if (screen == KingdomScreen.VoiceChoices) SettingsPage(1, true);
                else if (screen == KingdomScreen.Forest || screen == KingdomScreen.Animal || screen == KingdomScreen.Concert) Pause();
                else if (screen == KingdomScreen.Pause) ResumeGame();
                else if (screen == KingdomScreen.Settings) settingsBack();
                else if (screen == KingdomScreen.Controls) SettingsPage(5, true);
                else if (screen == KingdomScreen.Home) ShowExit();
                else if (screen == KingdomScreen.Exit) choices[0].activate();
                else ShowHome();
                return;
            }
            if (command == GameCommand.Listen)
            {
                if (screen == KingdomScreen.Forest) ListenForest();
                else if (screen == KingdomScreen.Animal) AnimalSound();
                else if (screen == KingdomScreen.Concert) PlayMelody();
                return;
            }
            if (command == GameCommand.Confirm || command == GameCommand.Interact)
            {
                if (screen == KingdomScreen.Forest) Position();
                else if (screen == KingdomScreen.Concert) { concert.BeginListening(); StopGuidance(); voice.SayThen(PlayMelody, "help_concert"); }
                else Activate();
            }
        }
        private void GamepadChanged(bool connected)
        {
            if (!connected)
            {
                Pause(); StopGuidance(); voice.Enqueue(true, null, "device_lost");
            }
            else voice.Enqueue(false, null, "device_back");
        }
        private void AudioChanged()
        {
            // Cancel interrupted cues before speaking. A fresh hint is always available.
            if (screen == KingdomScreen.Forest || screen == KingdomScreen.Animal || screen == KingdomScreen.Concert || RegionalScreen || screen == KingdomScreen.RegionHelp || LearningScreen || screen == KingdomScreen.LearningFeedback) Pause();
            StopGuidance(); voice.Enqueue(true, null, "audio_changed");
        }
        private void SaveFailed()
        {
            if (saveWarningShown) return;
            saveWarningShown = true;
            saveWarningPending = true;
        }
        private void Update()
        {
            UpdateLearningEcho();
            // Report after the current interaction so a following focus prompt cannot erase the warning.
            if (saveWarningPending && voice != null && !voice.IsSpeaking && guidance == null)
            {
                saveWarningPending = false;
                voice.Enqueue(true, null, save.ProgressReadOnly ? "reg_readonly" : "save_failed");
            }
        }
        private void OnApplicationFocus(bool focused) { if (!focused && input != null) Pause(); }
        private void OnApplicationQuit() { if (save != null) { save.SaveProgress(); save.SaveSettings(); } }
        private void OnDestroy()
        {
            if (input == null) return;
            input.Letter -= OnLearningLetter; input.LearningCommand -= OnLearningInputCommand;
            input.Navigate -= Navigate; input.Note -= PlayNote; input.Command -= Command; input.GamepadConnectionChanged -= GamepadChanged; input.BindingChanged -= BindingChanged;
            voice.CaptionChanged -= view.Caption; audioService.DeviceChanged -= AudioChanged; save.SaveFailed -= SaveFailed;
            view.MenuPointer -= PointerMenu; view.CommandPointer -= Command; view.DirectionPointer -= Navigate; view.NotePointer -= PlayNote;
            if (updates != null) updates.Cancel();
        }
    }
}
