using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameFlowManager
    {
        private RegionDefinition region;
        private RegionSession regional;
        private int regionalIndex;
        private bool regionBusy;
        private bool regionAssisted;
        private bool regionTutorial;
        private Action regionHelpBack;
        private string RegionTitle { get { return voice.Text(region.title).TrimEnd('。'); } }
        private bool RegionalScreen { get { return screen == KingdomScreen.RegionPlay || screen == KingdomScreen.RegionMusic || screen == KingdomScreen.RegionTutorial; } }
        private MenuEntry Spoken(string key, Action action, bool disabled = false) { return Entry(voice.Text(key).TrimEnd('。'), key, action, disabled); }
        private void ShowRegion(string id, bool replay = false)
        {
            game = "";
            region = Array.Find(content.regions, value => value.id == id);
            if (region == null) throw new ArgumentException("Unknown region.");
            if (!save.Progress.Region(id).introSeen || replay)
            {
                Action finish = () => { save.Progress.Region(id).introSeen = true; save.SaveProgress(); ShowRegionLevels(); };
                Menu(KingdomScreen.RegionIntro, RegionTitle, "第一次来到这里，先听一个故事。可以重听或跳过。", new List<MenuEntry> {
                    Spoken("reg_accept", finish), Spoken("reg_intro_skip", finish), Entry("返回王国", "home_return", () => ShowHome())
                }, id);
                view.RegionSummary(RegionTitle, voice.Text(region.intro));
                voice.Say(region.intro, "reg_accept");
            }
            else ShowRegionLevels();
        }
        private void ShowRegionLevels()
        {
            game = "";
            var entries = new List<MenuEntry>();
            RegionProgress progress = save.Progress.Region(region.id);
            if (progress.level >= 0 && progress.checkpoint != null && (!progress.checkpoint.finished || !save.Progress.completed.Contains(region.id + "-" + (progress.level + 1))))
                entries.Add(Spoken("reg_resume", () => StartRegionLevel(progress.level, true)));
            int completed = 0;
            for (int i = 0; i < region.levels.Length; i++)
            {
                int index = i; RegionLevel level = region.levels[i];
                bool done = save.Progress.completed.Contains(level.id);
                bool locked = i > 0 && !save.Progress.completed.Contains(region.levels[i - 1].id);
                if (done) completed++;
                entries.Add(new MenuEntry(voice.Text(level.title).TrimEnd('。') + (done ? " · 已收藏" : locked ? " · 待解锁" : ""),
                    locked ? new[] { level.title, "reg_locked" } : done ? new[] { level.title, "reg_done" } : new[] { level.title },
                    () => StartRegionLevel(index, false), null, locked));
            }
            entries.Add(Spoken("learn_adventure", () => ShowLearningList(region.id)));
            entries.Add(Spoken("reg_story", () => ShowRegion(region.id, true)));
            entries.Add(Entry("返回王国", "home_return", () => ShowHome()));
            Menu(KingdomScreen.RegionLevels, RegionTitle, "已完成 " + completed + " / 5 关 · 每关首次完成获得三颗星星", entries, region.id);
            voice.Say(region.title, "reg_progress", "n" + completed, entries[0].speech[0]);
        }
        private void StartRegionLevel(int index, bool restoring)
        {
            if (index < 0 || index >= 5 || (index > 0 && !save.Progress.completed.Contains(region.levels[index - 1].id))) { voice.Say("reg_locked"); return; }
            regionalIndex = index; game = region.id; regionAssisted = false;
            RegionProgress progress = save.Progress.Region(region.id);
            regional = new RegionSession(region.levels[index], restoring && progress.level == index ? progress.checkpoint : null);
            progress.level = index; progress.checkpoint = regional.State;
            regionTutorial = !restoring;
            SaveRegional();
            if (regional.State.finished) { CompleteRegionLevel(); return; }
            if (regionTutorial) RegionTutorial(); else DrawRegion(true);
        }
        private void SaveRegional()
        {
            if (regional == null || region == null) return;
            RegionProgress progress = save.Progress.Region(region.id);
            progress.level = regionalIndex; progress.checkpoint = regional.State;
            save.Progress.activeGame = region.id; lastSaveSucceeded = save.SaveProgress();
        }
        private void RegionTutorial()
        {
            regional.Suspended = true;
            Menu(KingdomScreen.RegionTutorial, voice.Text(regional.Level.title), voice.Text(regional.Level.goal), new List<MenuEntry> {
                Spoken("reg_ready", () => { regionTutorial = false; DrawRegion(true); }),
                Spoken("reg_practice", () => voice.Say(regional.Level.goal, RegionalHelpKey())),
                Spoken("reg_back", ShowRegionLevels)
            }, region.id);
            voice.Say(regional.Level.goal, RegionalHelpKey(), "reg_ready");
        }
        private string RegionalHelpKey()
        {
            switch (regional.Level.task)
            {
                case RegionTask.Map: return "reg_map_help";
                case RegionTask.Password: case RegionTask.Order: return "reg_sequence_help";
                case RegionTask.Pairs: return "reg_pairs_help";
                case RegionTask.Music: return "reg_music_help";
                default: return "reg_help";
            }
        }
        private void RegionMenu(List<MenuEntry> entries, int selected = 0)
        {
            entries.Add(Spoken("reg_listen", ListenRegion));
            entries.Add(Spoken("reg_hint", RegionHint));
            entries.Add(Entry("暂停冒险", "paused", Pause));
            Menu(KingdomScreen.RegionPlay, voice.Text(regional.Level.title), voice.Text(regional.Level.goal), entries, region.id, null, selected);
            view.RegionSummary(RegionTitle, RegionStatus());
        }
        private string RegionStatus()
        {
            RegionLevel level = regional.Level;
            string status = "已完成阶段：" + regional.State.stage;
            if (level.task == RegionTask.Pairs) status += "\n已配对卡片：" + string.Join("、", regional.State.matched.ConvertAll(i => (i + 1).ToString()).ToArray());
            if (level.task == RegionTask.Password || level.task == RegionTask.Order)
            {
                status += "\n当前输入：";
                foreach (int i in regional.Input) status += voice.Text(level.options[i]) + " ";
            }
            if (level.task == RegionTask.Quiz) status += "\n" + voice.Text(level.questions[regional.State.stage].prompt);
            if (level.task == RegionTask.Clues) status += "\n已听线索：" + ((regional.State.clues & 1) != 0 ? "第一条 " : "") + ((regional.State.clues & 2) != 0 ? "第二条" : "");
            if (level.task == RegionTask.Turns && regional.State.branch >= 0) status += "\n" + voice.Text(TurnKey());
            if ((level.task == RegionTask.Invitation || level.task == RegionTask.Sharing) && regional.State.branch >= 0) status = voice.Text(BranchReply());
            if (level.task == RegionTask.Bridge) status = "第 " + (regional.State.stage / 3 + 1) + " 段桥 · 第 " + (regional.State.stage % 3 + 1) + " 步";
            return status;
        }
        private void DrawRegion(bool announce = false, int selected = 0)
        {
            regional.Suspended = false;
            RegionLevel level = regional.Level;
            if (level.task == RegionTask.Map)
            {
                StopGuidance(); voice.ClearScene(); screen = KingdomScreen.RegionPlay; input.SetMusicMode(false); input.RepeatDirections = true;
                view.Page(voice.Text(level.title), voice.Text(level.goal), save.Progress.stars, "奇妙声音王国 / " + RegionTitle);
                view.Ocean(regional, voice.Text(level.sounds[regional.State.stage]), save.Progress.selectedPet);
            }
            else if (level.task == RegionTask.Music && regional.State.branch >= 0 && regional.State.stage == 0)
            {
                concert = new MusicSession(new[] { level.sequences[regional.State.branch].values }, 0);
                StopGuidance(); voice.ClearScene(); screen = KingdomScreen.RegionMusic; DrawRegionConcert(); PlayMelody(); return;
            }
            else
            {
                var entries = new List<MenuEntry>();
                switch (level.task)
                {
                    case RegionTask.Password: case RegionTask.Order:
                        if (regional.State.stage >= level.sequences.Length) entries.Add(Spoken("reg_light", ConfirmRegionalStep));
                        else
                        {
                            for (int i = 0; i < level.options.Length; i++)
                            {
                                int value = i; bool used = level.task == RegionTask.Order && regional.Input.Contains(i);
                                entries.Add(Spoken(level.options[i], () => AddRegionInput(value), used));
                            }
                            entries.Add(Spoken("reg_undo", () => { regional.Undo(); DrawRegion(); SpeakRegionInput(); }));
                            entries.Add(Spoken("reg_reset", () => { regional.ClearInput(); DrawRegion(); SpeakRegionInput(); }));
                            entries.Add(Spoken("reg_check", SubmitRegionInput));
                        }
                        break;
                    case RegionTask.Pairs:
                        if (regional.Mismatch) entries.Add(Spoken("reg_cover", () => { regional.CoverCards(); DrawRegion(true); }));
                        else for (int i = 0; i < level.cards.Length; i++)
                        {
                            int card = i;
                            if (regional.State.matched.Contains(i)) continue;
                            entries.Add(new MenuEntry("声音卡片 " + (i + 1), new[] { "reg_card", "n" + (i + 1) }, () => FlipRegionCard(card)));
                        }
                        break;
                    case RegionTask.Quiz:
                        RegionQuestion question = level.questions[regional.State.stage];
                        for (int i = 0; i < question.options.Length; i++) { int answer = i; entries.Add(Spoken(question.options[i], () => AnswerRegional(answer))); }
                        break;
                    case RegionTask.Clues:
                        if (regional.State.stage == 1) entries.Add(Spoken("reg_clock", ConfirmRegionalStep));
                        else
                        {
                            for (int i = 0; i < 2; i++) { int clue = i; entries.Add(Spoken(i == 0 ? "reg_clue_one" : "reg_clue_two", () => HearRegionalClue(clue))); }
                            for (int i = 0; i < level.options.Length; i++) { int answer = i; entries.Add(Spoken(level.options[i], () => AnswerRegional(answer))); }
                        }
                        break;
                    case RegionTask.Invitation: case RegionTask.Sharing: case RegionTask.Turns: case RegionTask.Music:
                        if (regional.State.branch < 0)
                            for (int i = 0; i < level.options.Length; i++) { int branch = i; entries.Add(Spoken(level.options[i], () => SelectRegionBranch(branch))); }
                        else entries.Add(Spoken(level.task == RegionTask.Turns ? "reg_turn" : level.task == RegionTask.Music ? "reg_celebrate" : "reg_accept", ConfirmRegionalStep));
                        break;
                    case RegionTask.Bridge:
                        for (int i = 0; i < level.options.Length; i++) { int step = i; entries.Add(Spoken(level.options[i], () => BridgeStep(step))); }
                        break;
                }
                RegionMenu(entries, selected);
            }
            if (announce)
            {
                if ((level.task == RegionTask.Password && regional.State.stage < level.sequences.Length) || level.task == RegionTask.Quiz || level.task == RegionTask.Order) ListenRegion();
                else SpeakRegionalState();
            }
        }
        private void SpeakRegionalState()
        {
            RegionLevel level = regional.Level;
            var words = new List<string> { "reg_resume", "reg_progress", "n" + regional.State.stage };
            if (level.task == RegionTask.Map) { words.Add("reg_target"); words.Add(level.sounds[regional.State.stage]); }
            else if (level.task == RegionTask.Quiz) words.Add(level.questions[regional.State.stage].prompt);
            else if (level.task == RegionTask.Turns && regional.State.branch >= 0) words.Add(TurnKey());
            else if ((level.task == RegionTask.Invitation || level.task == RegionTask.Sharing) && regional.State.branch >= 0) words.Add(BranchReply());
            else if (level.task == RegionTask.Pairs) words.Add("reg_cards_reset");
            if (level.task != RegionTask.Map && choices.Count > 0) words.AddRange(choices[focus].speech);
            voice.Say(words.ToArray());
        }
        private void AddRegionInput(int value)
        {
            if (regionBusy) return;
            regional.Add(value);
            bool full = regional.Input.Count == regional.Sequence.Length;
            DrawRegion(false, full ? regional.Level.options.Length + 2 : value);
            SpeakRegionInput();
            if (regionAssisted && !full) voice.Enqueue(false, null, "reg_hint_answer", regional.Level.options[regional.Sequence[regional.Input.Count]]);
        }
        private void SpeakRegionInput()
        {
            var words = new List<string> { "reg_input" };
            foreach (int value in regional.Input) words.Add(regional.Level.options[value]);
            words.Add(regional.Input.Count == regional.Sequence.Length ? "reg_full" : "reg_short"); voice.Say(words.ToArray());
        }
        private void SubmitRegionInput()
        {
            RegionResult result = regional.Submit();
            if (result == RegionResult.Ignored) { voice.Say("reg_short"); return; }
            ApplyRegionResult(result);
        }
        private void FlipRegionCard(int index)
        {
            if (regionBusy) return;
            string sound = regional.Level.cards[index]; int first = regional.FirstCard;
            RegionResult result = regional.Flip(index);
            if (result == RegionResult.Ignored) return;
            SaveRegional();
            if (result == RegionResult.Finished) { CompleteRegionLevel(); return; }
            DrawRegion();
            if (result == RegionResult.Retry) voice.Say(regional.Level.cards[first], sound, "reg_cover");
            else PlayRegionalSound(sound, result == RegionResult.StageComplete ? "reg_next_stage" : null);
        }
        private void AnswerRegional(int answer)
        {
            RegionLevel level = regional.Level;
            string feedback = level.task == RegionTask.Quiz ? level.questions[regional.State.stage].feedback : null;
            RegionResult result = regional.Choose(answer);
            if (result == RegionResult.Ignored) { voice.Say("reg_missing_clues"); return; }
            if (result == RegionResult.Retry)
            {
                if (feedback != null) voice.Say("reg_retry", feedback);
                else voice.Say("reg_retry", level.clues[answer == 0 ? 0 : 1]);
                return;
            }
            ApplyRegionResult(result);
        }
        private void HearRegionalClue(int index)
        {
            StopGuidance(); regionBusy = true;
            voice.SayThen(() => { regional.HearClue(index); SaveRegional(); regionBusy = false; }, regional.Level.clues[index], "reg_heard");
        }
        private string BranchReply() { return (regional.Level.task == RegionTask.Invitation ? "friendship_greet_reply_" : "friendship_share_reply_") + regional.State.branch; }
        private string TurnKey() { return "friendship_turn_" + ((regional.State.branch + regional.State.stage) % 3); }
        private void SelectRegionBranch(int branch)
        {
            if (regionBusy || regional.Choose(branch) == RegionResult.Ignored) return;
            SaveRegional(); DrawRegion();
            if (regional.Level.task == RegionTask.Invitation || regional.Level.task == RegionTask.Sharing)
                PlayRegionalSound(regional.Level.task == RegionTask.Invitation ? "sound_drum" : "sound_shaker", BranchReply());
            else if (regional.Level.task == RegionTask.Turns) voice.Say(TurnKey());
        }
        private void ConfirmRegionalStep()
        {
            if (regionBusy) return;
            RegionTask task = regional.Level.task;
            if (task == RegionTask.Turns || task == RegionTask.Music)
            {
                StopGuidance(); regionBusy = true;
                guidance = StartCoroutine(ConfirmWithSound(task == RegionTask.Music ? "celebration" : "drum"));
            }
            else ApplyRegionResult(regional.ConfirmStep());
        }
        private IEnumerator ConfirmWithSound(string sound)
        {
            yield return audioService.Cue(sound);
            if (regional.Level.task == RegionTask.Music)
            {
                bool done = false; voice.SayThen(() => done = true, "reg_party"); while (!done) yield return null;
            }
            guidance = null; regionBusy = false; ApplyRegionResult(regional.ConfirmStep());
        }
        private void BridgeStep(int step)
        {
            if (regionBusy) return;
            RegionResult result = regional.Choose(step);
            if (result == RegionResult.Retry) { voice.Say("reg_wait_board", regional.Level.options[regional.State.stage % 3]); return; }
            ApplyRegionResult(result);
            if (result != RegionResult.Finished) voice.Say("friendship_bridge_done_" + step, regional.Level.options[regional.State.stage % 3]);
        }
        private void ApplyRegionResult(RegionResult result)
        {
            if (result == RegionResult.Ignored) return;
            SaveRegional();
            if (result == RegionResult.Finished) { CompleteRegionLevel(); return; }
            DrawRegion();
            if (result == RegionResult.Retry) voice.Say("reg_retry");
            else if (regionAssisted) RegionHint(); else SpeakRegionalState();
        }
        private void MoveRegion(Vector2 direction)
        {
            if (regionBusy || regional.Suspended) return;
            RegionResult result = regional.Move(new GridPoint((int)direction.x, (int)direction.y));
            if (result == RegionResult.Blocked) { audioService.Effect("blocked"); voice.Say("blocked"); return; }
            if (result == RegionResult.Ignored) return;
            audioService.Effect(result == RegionResult.Changed ? "step" : "shell_pickup"); SaveRegional();
            if (result == RegionResult.Finished) { CompleteRegionLevel(); return; }
            DrawRegion();
            if (result == RegionResult.StageComplete) voice.Say("reg_next_stage", "reg_target", regional.Level.sounds[regional.State.stage]);
            else if (regionAssisted) ListenRegion(); else RegionPosition();
        }
        private void RegionPosition()
        {
            voice.Say("position", "n" + (regional.Position.x + 1), "column", "n" + (regional.Position.y + 1), "row", "reg_target", regional.Level.sounds[regional.State.stage]);
        }
        private void PlayRegionalSound(string key, string after = null)
        {
            StopGuidance(); voice.Clear(); regionBusy = true;
            guidance = StartCoroutine(RegionalSound(key, after));
        }
        private IEnumerator RegionalSound(string key, string after)
        {
            yield return audioService.Cue(key.Replace("sound_", ""));
            bool done = false;
            voice.SayThen(() => done = true, after == null ? new[] { key } : new[] { key, after });
            while (!done) yield return null;
            guidance = null; regionBusy = false;
        }
        private void ListenRegion()
        {
            if (screen == KingdomScreen.RegionMusic) { PlayMelody(); return; }
            StopGuidance(); voice.Clear();
            RegionLevel level = regional.Level;
            if (level.task == RegionTask.Map)
            {
                List<GridPoint> path = PathFinder.Find(level.map, regional.Position, level.targets[regional.State.stage]);
                if (path == null || path.Count == 0) return;
                string direction = PathFinder.DirectionKey(regional.Position, path[0]);
                regionBusy = true; guidance = StartCoroutine(RegionalDirection(direction, path.Count));
            }
            else if (level.task == RegionTask.Password && regional.State.stage < level.sequences.Length)
            { regionBusy = true; guidance = StartCoroutine(PasswordDemonstration()); }
            else if (!string.IsNullOrEmpty(level.material)) voice.Say(level.material, level.task == RegionTask.Quiz ? level.questions[regional.State.stage].prompt : "reg_check");
            else if (level.task == RegionTask.Pairs && regional.FirstCard >= 0) PlayRegionalSound(level.cards[regional.FirstCard]);
            else if (level.task == RegionTask.Invitation || level.task == RegionTask.Sharing) voice.Say(regional.State.branch >= 0 ? BranchReply() : level.goal);
            else if (level.task == RegionTask.Turns && regional.State.branch >= 0) voice.Say(TurnKey());
            else voice.Say(level.goal);
        }
        private IEnumerator RegionalDirection(string direction, int distance)
        {
            yield return audioService.Cue(direction, direction == "left" ? -.75f : direction == "right" ? .75f : 0);
            bool done = false; voice.SayThen(() => done = true, "reg_target", regional.Level.sounds[regional.State.stage], direction, "distance", "n" + distance, "steps");
            while (!done) yield return null;
            guidance = null; regionBusy = false;
        }
        private IEnumerator PasswordDemonstration()
        {
            foreach (int item in regional.Sequence)
            {
                string key = regional.Level.options[item];
                yield return audioService.Cue(key.Replace("sound_", ""));
                bool done = false; voice.SayThen(() => done = true, key); while (!done) yield return null;
            }
            guidance = null; regionBusy = false; voice.Say("your_turn");
        }
        private void ShowRegionHelp()
        {
            bool music = screen == KingdomScreen.RegionMusic;
            bool tutorial = screen == KingdomScreen.RegionTutorial;
            StopGuidance(); regional.Suspended = true;
            regionHelpBack = () => { if (tutorial) RegionTutorial(); else if (music) { regional.Suspended = false; screen = KingdomScreen.RegionMusic; DrawRegionConcert(); PlayMelody(); } else DrawRegion(true); };
            Menu(KingdomScreen.RegionHelp, "一起想一想", voice.Text(regional.Level.goal), new List<MenuEntry> {
                Spoken("reg_listen", () => { regionHelpBack(); if (!music && !tutorial) ListenRegion(); }),
                Spoken("reg_hint", () => { regionHelpBack(); if (!tutorial) RegionHint(); }),
                Spoken("reg_assist", () => { regionAssisted = true; regionHelpBack(); if (!tutorial) RegionHint(); }),
                Entry("继续冒险", "resume", () => regionHelpBack())
            }, region.id);
            voice.Say(RegionalHelpKey(), "reg_hint");
        }
        private void RegionHint()
        {
            if (screen == KingdomScreen.RegionMusic)
            {
                StopGuidance(); concert.EndListening();
                voice.Say("reg_hint_answer", "note_" + concert.Sequence[concert.NoteIndex]); return;
            }
            RegionLevel level = regional.Level;
            if (level.task == RegionTask.Map) { ListenRegion(); return; }
            if (level.task == RegionTask.Password || level.task == RegionTask.Order)
            {
                if (regional.State.stage >= level.sequences.Length) { voice.Say("reg_light"); return; }
                int index = Math.Min(regional.Input.Count, regional.Sequence.Length - 1);
                voice.Say("reg_hint_answer", level.options[regional.Sequence[index]]);
            }
            else if (level.task == RegionTask.Pairs)
            {
                if (regional.Mismatch) voice.Say("reg_cover");
                else if (regional.FirstCard < 0) voice.Say("reg_pair_first");
                else voice.Say("reg_pair_hint", "n" + (regional.MatchingCard() + 1));
            }
            else if (level.task == RegionTask.Quiz) voice.Say(level.questions[regional.State.stage].feedback);
            else if (level.task == RegionTask.Clues)
            {
                regionBusy = true;
                voice.SayThen(() => { regional.HearClue(0); regional.HearClue(1); SaveRegional(); regionBusy = false; }, level.clues[0], level.clues[1], level.options[level.answer]);
            }
            else if (level.task == RegionTask.Bridge) voice.Say("reg_hint_answer", level.options[regional.State.stage % 3]);
            else voice.Say(level.goal);
        }
        private void DrawRegionConcert(int note = -1)
        {
            view.Page(voice.Text(regional.Level.title), "数字 1—8 演奏 · 伙伴逐音提示可从帮助中开启", save.Progress.stars, "奇妙声音王国 / 友谊乐园");
            view.Concert(concert, note, true); input.SetMusicMode(true); input.RepeatDirections = false;
        }
        private void PlayRegionNote(int note)
        {
            NoteResult result = concert.Play(note);
            if (result == NoteResult.Ignored) return;
            audioService.Effect("note_" + note); DrawRegionConcert(note);
            if (result == NoteResult.Finished) { regional.CompleteMusic(concert); SaveRegional(); DrawRegion(true); }
            else if (result == NoteResult.TryAgain) voice.Say("concert_retry", "note_" + concert.Sequence[0]);
            else if (regionAssisted) voice.Say("reg_hint_answer", "note_" + concert.Sequence[concert.NoteIndex]);
        }
        private void CompleteRegionLevel()
        {
            if (!regional.State.finished) return;
            SaveRegional();
            GrantReward(regional.Level.id);
        }
        private void ShowEnding()
        {
            if (!save.Progress.KingdomComplete) { ShowHome(); return; }
            Action done = () => { save.Progress.endingSeen = true; save.SaveProgress(); ShowHome(); };
            Menu(KingdomScreen.Ending, "声音树重新歌唱", "自然 · 旋律 · 方向 · 故事 · 友谊", new List<MenuEntry> { Spoken("reg_ending_finish", done) }, "collection");
            voice.Say("reg_ending", "reg_ending_finish");
        }
        private bool HandleRegionCommand(GameCommand command)
        {
            if (screen == KingdomScreen.Ending && (command == GameCommand.Cancel || command == GameCommand.Pause)) { choices[0].activate(); return true; }
            if (screen == KingdomScreen.RegionIntro && (command == GameCommand.Cancel || command == GameCommand.Pause)) { choices[1].activate(); return true; }
            if (screen == KingdomScreen.RegionHelp)
            {
                if (command == GameCommand.Cancel || command == GameCommand.Pause) { regionHelpBack(); return true; }
                if (command == GameCommand.Help) { voice.Say(RegionalHelpKey()); return true; }
            }
            if (!RegionalScreen) return false;
            if (command == GameCommand.Cancel || command == GameCommand.Pause) { Pause(); return true; }
            if (command == GameCommand.Help) { ShowRegionHelp(); return true; }
            if (command == GameCommand.Repeat) { voice.Repeat(); return true; }
            if (command == GameCommand.Listen) { if (regionTutorial) voice.Say(regional.Level.goal, RegionalHelpKey()); else ListenRegion(); return true; }
            if (command == GameCommand.Confirm || command == GameCommand.Interact)
            {
                if (regionBusy) return true;
                if (screen == KingdomScreen.RegionMusic) { PlayMelody(); return true; }
                if (!regionTutorial && regional.Level.task == RegionTask.Map) RegionPosition(); else Activate();
                return true;
            }
            return false;
        }
    }
}
