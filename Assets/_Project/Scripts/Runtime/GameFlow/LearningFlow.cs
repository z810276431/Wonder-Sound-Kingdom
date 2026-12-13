using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using WonderSound.Core;

namespace WonderSound
{
    public sealed partial class GameFlowManager
    {
        private LearningSession learning;
        private string learningFilter = "";
        private bool learningInputFocus = true;
        private bool learningEchoPending;
        private float learningEchoAt;
        private string learningFeedback;
        private bool LearningScreen { get { return screen == KingdomScreen.LearningPlay || screen == KingdomScreen.LearningCandidates || screen == KingdomScreen.LearningPad || screen == KingdomScreen.LearningHelp; } }
        private void ShowLearningHub(bool replayIntro = false)
        {
            game = "";
            if (save.Progress.LearningComplete && !save.Progress.learningEndingSeen) { ShowLearningEnding(); return; }
            if (!save.Progress.learningIntroSeen || replayIntro)
            {
                Action finish = () => { save.Progress.learningIntroSeen = true; save.SaveProgress(); ShowLearningHub(); };
                Menu(KingdomScreen.LearningIntro, "智慧探险篇", "算一算、拼一拼，再把邀请写给朋友。", new List<MenuEntry> {
                    Spoken("learn_enter", finish), Entry("跳过介绍", "story_skip", finish), Entry("返回王国", "home_return", () => ShowHome())
                }, "collection");
                view.RegionSummary("王国小帮手的邀请", voice.Text("learn_intro")); voice.Say("learn_intro", "learn_enter"); return;
            }
            var entries = new List<MenuEntry> {
                Spoken("learn_math", () => ShowLearningList("track-0")), Spoken("learn_pinyin", () => ShowLearningList("track-1")),
                Spoken("learn_typing", () => ShowLearningList("track-2")), Spoken("learn_all", () => ShowLearningList("")),
                Spoken("learn_levels", ShowLearningSettings), Spoken("learn_records", ShowLearningRecords),
                Spoken("learn_intro_replay", () => ShowLearningHub(true))
            };
            if (save.Progress.LearningComplete) entries.Add(Spoken("learn_ending_replay", ShowLearningEnding));
            entries.Add(Entry("返回王国", "home_return", () => ShowHome()));
            Menu(KingdomScreen.LearningHub, "智慧探险篇", "十五个任务 · 数学、拼音和打字分别选择难度", entries, "collection", "learn_hub");
        }
        private void ShowLearningList(string filter)
        {
            game = ""; learningFilter = filter;
            var entries = new List<MenuEntry>();
            foreach (LearningLesson item in content.lessons)
            {
                bool include = string.IsNullOrEmpty(filter) || item.region == filter;
                if (filter.StartsWith("track-", StringComparison.Ordinal))
                { int track = int.Parse(filter.Substring(6), CultureInfo.InvariantCulture); include = Array.Exists(item.rounds, round => (int)round.track == track); }
                if (!include) continue;
                LearningLesson lesson = item; bool done = save.Progress.completed.Contains(item.id);
                entries.Add(new MenuEntry(voice.Text(item.title).TrimEnd('。') + (done ? " · 已完成" : ""), done ? new[] { item.title, "reg_done" } : new[] { item.title }, () => ShowLearningLesson(lesson.id)));
            }
            entries.Add(Spoken("learn_levels", ShowLearningSettings)); entries.Add(Entry("返回智慧探险", "back", () => ShowLearningHub()));
            Menu(KingdomScreen.LearningList, "选择一项进阶任务", "每个任务三小题 · 可随时暂停、重听和修改", entries, filter == "music" ? "concert" : filter, "learn_enter");
        }
        private void ShowLearningSettings()
        {
            var s = save.Settings;
            Action<LearningTrack> change = track => {
                if (track == LearningTrack.Math) s.mathTier = (s.mathTier + 1) % 3;
                else if (track == LearningTrack.Pinyin) s.pinyinTier = (s.pinyinTier + 1) % 3;
                else s.typingTier = (s.typingTier + 1) % 3;
                save.SaveSettings(); int selected = focus; ShowLearningSettings(); focus = selected; view.Focus(focus); voice.Say(choices[focus].speech);
            };
            var entries = new List<MenuEntry>();
            foreach (LearningTrack track in new[] { LearningTrack.Math, LearningTrack.Pinyin, LearningTrack.Typing })
            {
                LearningTrack current = track; int tier = track == LearningTrack.Math ? s.mathTier : track == LearningTrack.Pinyin ? s.pinyinTier : s.typingTier;
                string key = track == LearningTrack.Math ? "learn_math" : track == LearningTrack.Pinyin ? "learn_pinyin" : "learn_typing";
                entries.Add(new MenuEntry(voice.Text(key) + " " + voice.Text("learn_tier_" + tier), new[] { key, "learn_tier_" + tier }, () => change(current)));
            }
            entries.Add(Entry("返回任务列表", "back", () => ShowLearningList(learningFilter)));
            Menu(KingdomScreen.LearningSettings, "选择已经学过的内容", "调整影响新开的练习；继续旧练习保持原题和原难度。", entries, "collection");
            voice.Say("learn_math_tier", "learn_pinyin_tier", "learn_typing_tier", entries[0].speech[0]);
        }
        private void ShowLearningLesson(string id)
        {
            var lesson = Array.Find(content.lessons, item => item.id == id);
            var checkpoint = save.Progress.LessonProgress(id);
            var entries = new List<MenuEntry>();
            if (checkpoint != null && (checkpoint.round < 3 || !save.Progress.completed.Contains(id))) entries.Add(Spoken("learn_resume", () => StartLearning(id, true, false)));
            entries.Add(Spoken("learn_start", () => StartLearning(id, false, false)));
            entries.Add(Spoken("learn_practice", () => StartLearning(id, false, true)));
            entries.Add(Spoken("learn_levels", ShowLearningSettings));
            entries.Add(Entry("返回任务列表", "back", () => ShowLearningList(learningFilter)));
            Menu(KingdomScreen.LearningLesson, voice.Text(lesson.title), voice.Text(lesson.description), entries, lesson.region == "music" ? "concert" : lesson.region);
            voice.Say(lesson.title, lesson.description, entries[0].speech[0]);
        }
        private void StartLearning(string id, bool restore, bool practice)
        {
            LearningLesson lesson = Array.Find(content.lessons, item => item.id == id);
            if (lesson == null) { voice.Say("no_continue"); return; }
            LearningCheckpoint saved = restore ? save.Progress.LessonProgress(id) : null;
            if (saved == null) saved = new LearningCheckpoint { lessonId = id, mathTier = save.Settings.mathTier, pinyinTier = save.Settings.pinyinTier, typingTier = save.Settings.typingTier, set = practice ? 1 : 0 };
            learning = new LearningSession(lesson, content.lexicon, saved); game = "learning";
            save.Progress.learning.RemoveAll(item => item.lessonId == id); save.Progress.learning.Add(learning.State);
            SaveLearning();
            if (learning.Finished) { FinishLearning(); return; }
            DrawLearning(true);
            if (learning.Recovered) voice.Enqueue(false, null, "learn_recovered");
        }
        private void SaveLearning()
        {
            if (learning == null) return;
            save.Progress.activeGame = "learning"; save.Progress.activeLesson = learning.Lesson.id; lastSaveSucceeded = save.SaveProgress();
        }
        private string LearningModeKey()
        {
            switch (learning.Question.kind)
            {
                case LearningKind.Math: return "learn_numeric";
                case LearningKind.Spelling: return "learn_spelling";
                case LearningKind.Tone: return "learn_tone";
                case LearningKind.Keys: return "learn_keyboard";
                default: return "learn_chinese";
            }
        }
        private void DrawLearning(bool speak = false)
        {
            learning.Suspended = false;
            if (learning.State.candidates) { DrawLearningCandidates(); return; }
            learningInputFocus = true;
            var entries = new List<MenuEntry>();
            if (learning.Question.kind == LearningKind.Tone)
                for (int i = 1; i <= 5; i++) { int tone = i; entries.Add(Spoken("learn_tone_" + i, () => { learning.ClearDraft(); learning.Insert((char)('0' + tone), true); SubmitLearning(); })); }
            entries.Add(Spoken("learn_edit", () => { learningInputFocus = true; RefreshLearningView(); voice.Say(LearningModeKey(), "learn_field"); }));
            entries.Add(Spoken("learn_submit", SubmitLearning));
            entries.Add(Spoken("learn_listen", SpeakLearningQuestion));
            entries.Add(Spoken("learn_read", ReadLearning));
            entries.Add(Spoken("learn_help", ShowLearningHelp));
            entries.Add(Spoken("learn_keys", () => ShowLearningPad(-1)));
            entries.Add(Spoken("learn_delete", DeleteLearning));
            entries.Add(Spoken("learn_clear", () => { learning.ClearDraft(); SaveLearning(); RefreshLearningView(); voice.Say("learn_empty"); }));
            entries.Add(Spoken("learn_left", () => MoveLearningCursor(-1)));
            entries.Add(Spoken("learn_right", () => MoveLearningCursor(1)));
            if (learning.Question.kind == LearningKind.Chinese)
            {
                entries.Add(Spoken("learn_space", OpenLearningCandidates));
                entries.Add(Spoken("learn_period", () => LearningPunctuation('。')));
                entries.Add(Spoken("learn_comma", () => LearningPunctuation('，')));
            }
            entries.Add(Entry("暂停练习", "paused", Pause));
            Menu(KingdomScreen.LearningPlay, voice.Text(learning.Lesson.title), "第 " + (learning.State.round + 1) + " / 3 题 · " + voice.Text("learn_tier_" + learning.Tier).TrimEnd('。') + " · 当前小步 " + (learning.State.part + 1), entries, learning.Lesson.region);
            RefreshLearningView();
            if (speak) SpeakLearningQuestion();
        }
        private void RefreshLearningView()
        {
            view.LearningPanel(voice.Text(learning.Question.prompt), learning.State, learning.Question.kind, learningInputFocus);
        }
        private void SpeakLearningQuestion()
        {
            learningEchoPending = false;
            var words = new List<string> { learning.Question.prompt, LearningModeKey() };
            if (learning.Question.kind == LearningKind.Math && learning.Question.calculation.Length > 1) words.Add(learning.Question.examples[learning.State.part]);
            if (learning.Question.kind == LearningKind.Spelling) { words.Add("round"); words.Add("n" + (learning.State.part + 1)); words.Add("round_end"); }
            if (learning.Question.kind == LearningKind.Tone || learning.Question.kind == LearningKind.Spelling) words.Add(learning.Question.model);
            words.Add("learn_field"); voice.Say(words.ToArray());
        }
        private string CharacterKey(char c)
        {
            if (c >= 'a' && c <= 'z') return "learn_letter_" + c;
            if (c >= '0' && c <= '9') return "n" + c;
            if (c == ' ') return "learn_key_space";
            if (c == '。') return "learn_period";
            if (c == '，') return "learn_comma";
            if (c == 'ü') return "learn_key_v";
            var word = Array.Find(content.lexicon, item => item.text == c.ToString());
            return word == null ? "learn_input" : word.pronunciation;
        }
        private void AppendTypedSpeech(List<string> words, string text)
        {
            if (text.Length == 0) { words.Add("learn_empty"); return; }
            var exact = Array.Find(content.lexicon, item => item.text == text);
            if (exact != null) { words.Add(exact.pronunciation); return; }
            if (learning != null && learning.Question.kind == LearningKind.Chinese && text == learning.Question.answer && !string.IsNullOrEmpty(learning.Question.model)) { words.Add(learning.Question.model); return; }
            foreach (char c in text) words.Add(CharacterKey(c));
        }
        private void ReadLearning()
        {
            learningEchoPending = false;
            var words = new List<string>();
            if (learning.Question.kind == LearningKind.Chinese)
            {
                words.Add("learn_draft"); AppendTypedSpeech(words, learning.State.draft);
                if (learning.State.buffer.Length > 0) { words.Add("learn_comp"); AppendTypedSpeech(words, learning.State.buffer); }
            }
            else
            {
                words.Add("learn_input");
                int number;
                if (learning.Question.kind == LearningKind.Math && int.TryParse(learning.State.buffer, out number) && number >= 0 && number <= 100) words.Add("n" + number);
                else AppendTypedSpeech(words, learning.State.buffer);
            }
            voice.Say(words.ToArray());
        }
        private void OnLearningLetter(char c)
        {
            if (screen != KingdomScreen.LearningPlay || learning == null || learning.Suspended) return;
            if (!learning.Insert(c)) { audioService.Effect("blocked"); return; }
            StopGuidance();
            learningInputFocus = true; SaveLearning(); RefreshLearningView();
            // Only the latest input is spoken, so quick typing never queues stale letters.
            learningEchoPending = true; learningEchoAt = Time.unscaledTime + .18f;
        }
        private void UpdateLearningEcho()
        { if (learningEchoPending && screen == KingdomScreen.LearningPlay && Time.unscaledTime >= learningEchoAt) ReadLearning(); }
        private void DeleteLearning()
        {
            if (learning == null) return;
            string removed = learning.Backspace(); SaveLearning();
            if (screen == KingdomScreen.LearningCandidates) DrawLearning(); else RefreshLearningView();
            learningEchoPending = false;
            var words = new List<string> { "learn_deleted" }; AppendTypedSpeech(words, removed);
            words.Add("learn_input"); AppendTypedSpeech(words, learning.State.buffer.Length > 0 ? learning.State.buffer : learning.State.draft);
            voice.Say(words.ToArray());
        }
        private void MoveLearningCursor(int direction)
        {
            learning.MoveCursor(direction); SaveLearning(); RefreshLearningView();
            int cursor = learning.State.buffer.Length > 0 || learning.Question.kind != LearningKind.Chinese ? learning.State.cursor : learning.State.draftCursor;
            voice.Say("learn_cursor", "n" + cursor, "learn_cursor_end");
        }
        private void OpenLearningCandidates()
        {
            if (!learning.OpenCandidates()) { voice.Say("learn_no_candidates"); return; }
            SaveLearning(); DrawLearningCandidates();
        }
        private void DrawLearningCandidates()
        {
            var candidates = learning.Candidates();
            if (candidates.Length == 0) { learning.CloseCandidates(); DrawLearning(); voice.Say("learn_no_candidates"); return; }
            var entries = new List<MenuEntry>();
            for (int i = 0; i < candidates.Length; i++)
            {
                int index = i; var word = candidates[i];
                entries.Add(new MenuEntry(word.text + " · " + voice.Text(word.speech).TrimEnd('。'), new[] { word.speech }, () => {
                    if (!learning.CommitCandidate(index)) return;
                    SaveLearning(); DrawLearning(); voice.Say("learn_committed", word.speech);
                }));
            }
            entries.Add(Spoken("learn_back_comp", () => { learning.CloseCandidates(); SaveLearning(); DrawLearning(); ReadLearning(); }));
            entries.Add(Entry("暂停练习", "paused", Pause));
            Menu(KingdomScreen.LearningCandidates, "听释义，再选择汉字", "拼音：" + learning.State.buffer + " · 空格或确认选字，不会提交整句话", entries, "castle");
            view.LearningPanel(voice.Text(learning.Question.prompt), learning.State, learning.Question.kind, false);
            voice.Say("learn_candidate", candidates[0].speech);
        }
        private void LearningPunctuation(char c)
        {
            if (!learning.InsertPunctuation(c)) { voice.Say("learn_uncommitted"); return; }
            SaveLearning(); RefreshLearningView(); voice.Say(CharacterKey(c));
        }
        private void SubmitLearning()
        {
            if (learning == null || learning.Suspended) return;
            learningEchoPending = false; StopGuidance();
            if (learning.Question.kind == LearningKind.Chinese && learning.State.buffer.Length > 0) { voice.Say("learn_uncommitted"); return; }
            string feedback = learning.Question.feedback;
            LearningCheck result = learning.Check(save.Progress.learningRecords); SaveLearning();
            if (result == LearningCheck.Finished) { learningFeedback = feedback; FinishLearning(); return; }
            if (result == LearningCheck.RoundComplete)
            {
                Menu(KingdomScreen.LearningFeedback, "又帮朋友完成了一步", voice.Text(feedback), new List<MenuEntry> {
                    Spoken("learn_next", () => DrawLearning(true)), Entry("暂停练习", "paused", Pause)
                }, learning.Lesson.region, feedback);
                return;
            }
            if (result == LearningCheck.PartComplete) { DrawLearning(); voice.Say("learn_part_done"); voice.Enqueue(false, null, learning.Question.kind == LearningKind.Math ? learning.Question.examples[learning.State.part] : "learn_spelling"); return; }
            RefreshLearningView();
            voice.Say(result == LearningCheck.Empty ? "learn_empty" : result == LearningCheck.WrongTone ? "learn_wrong_tone" : result == LearningCheck.MissingTone ? "learn_need_tone" : result == LearningCheck.NeedsEdit ? "learn_need_edit" : "learn_retry");
        }
        private void ShowLearningHelp()
        {
            learningEchoPending = false;
            Menu(KingdomScreen.LearningHelp, "一步一步来", "提示后完成也有完整奖励；练习卡会记录使用过帮助。", new List<MenuEntry> {
                Spoken("learn_listen", () => { DrawLearning(); SpeakLearningQuestion(); }),
                Spoken("learn_help", () => GiveLearningHint(false)), Spoken("learn_assist", () => GiveLearningHint(true)),
                Spoken("learn_model", () => { learning.UseHint(); SaveLearning(); DrawLearning(); SpeakLearningModel(); }),
                Entry("继续练习", "resume", () => DrawLearning())
            }, learning.Lesson.region, "learn_hint_note");
        }
        private void SpeakLearningModel()
        {
            if (learning.Lesson.id == "advanced-music-1")
            {
                StopGuidance(); voice.Clear(); guidance = StartCoroutine(LearningBeatModel()); return;
            }
            var question = learning.Question; var words = new List<string>();
            if (!string.IsNullOrEmpty(question.marked)) view.RegionSummary("标准示范 · 提示后练习", question.marked + "\n\n" + voice.Text(question.hint));
            if (question.kind == LearningKind.Keys) words.Add("learn_key_position");
            if (question.examples != null && (question.kind == LearningKind.Spelling || question.kind == LearningKind.Keys)) words.AddRange(question.examples);
            if (!string.IsNullOrEmpty(question.model)) words.Add(question.model);
            if (words.Count == 0) words.Add(question.hint);
            voice.Say(words.ToArray());
        }
        private IEnumerator LearningBeatModel()
        {
            var step = learning.Question.calculation[0];
            int groups = step.operation == MathOperation.Multiply ? step.left : 2;
            int beats = step.right;
            for (int group = 0; group < groups; group++)
            {
                bool spoken = false; voice.SayThen(() => spoken = true, "round", "n" + (group + 1), "round_end");
                while (!spoken) yield return null;
                for (int beat = 0; beat < beats; beat++) yield return audioService.Cue("drum");
            }
            guidance = null; voice.Say("your_turn");
        }
        private void GiveLearningHint(bool full)
        {
            learning.UseHint(); SaveLearning(); DrawLearning();
            var words = new List<string> { "learn_hint_note", learning.Question.hint };
            if (full)
            {
                string shown = learning.Question.kind == LearningKind.Math ? learning.CurrentMathAnswer().ToString(CultureInfo.InvariantCulture) : learning.Question.marked;
                view.RegionSummary("伙伴带着做", shown + "\n\n可以回到输入区，逐步填写并检查。");
                if (learning.Question.kind == LearningKind.Math) words.Add("n" + learning.CurrentMathAnswer());
                else if (learning.Question.kind == LearningKind.Chinese)
                {
                    string target = learning.Question.answer;
                    foreach (char c in target)
                    {
                        var word = Array.Find(content.lexicon, item => item.text == c.ToString());
                        if (word == null) words.Add(CharacterKey(c));
                        else { words.Add(word.speech); foreach (char letter in word.code) words.Add(CharacterKey(letter)); }
                    }
                }
                else AppendTypedSpeech(words, learning.Question.kind == LearningKind.Spelling ? learning.Question.syllables[learning.State.part] : learning.Question.answer);
            }
            voice.Say(words.ToArray());
        }
        private void ShowLearningPad(int group)
        {
            learningEchoPending = false; var entries = new List<MenuEntry>();
            if (group < 0)
            {
                for (int i = 0; i < 5; i++) { int selected = i; entries.Add(Spoken("learn_group_" + i, () => ShowLearningPad(selected))); }
            }
            else
            {
                string values = new[] { "abcdefg", "hijklmn", "opqrstu", "vwxyz", "0123456789" }[group];
                foreach (char value in values)
                {
                    char c = value;
                    entries.Add(Spoken(CharacterKey(c), () => {
                        if (!learning.Insert(c, true)) { voice.Say("learn_retry"); return; }
                        SaveLearning(); ShowLearningPad(group); voice.Say("learn_selected_note", CharacterKey(c));
                    }));
                }
                entries.Add(Entry("返回键组", "back", () => ShowLearningPad(-1)));
            }
            if (learning.Question.kind == LearningKind.Keys) entries.Add(Spoken("learn_key_space", () => { learning.Insert(' ', true); SaveLearning(); ShowLearningPad(group); voice.Say("learn_key_space"); }));
            entries.Add(Spoken("learn_delete", () => { learning.Backspace(); SaveLearning(); ShowLearningPad(group); ReadLearning(); }));
            entries.Add(Spoken("learn_read", ReadLearning)); entries.Add(Spoken("learn_edit", () => DrawLearning()));
            Menu(KingdomScreen.LearningPad, "选一个键，加入输入", "选项输入不计作实体键盘熟练度，故事奖励相同。", entries, "castle", "learn_selected_note");
            view.LearningPanel(voice.Text(learning.Question.prompt), learning.State, learning.Question.kind, false);
        }
        private void FinishLearning()
        {
            learningEchoPending = false;
            bool fresh = save.Progress.Award(learning.Lesson.id);
            int oldStars = save.Progress.stars - (fresh ? 3 : 0);
            save.Progress.activeGame = ""; lastSaveSucceeded = save.SaveProgress();
            var entries = new List<MenuEntry> { Spoken("learn_practice", () => StartLearning(learning.Lesson.id, false, learning.State.set == 0)),
                Entry("返回进阶任务", "back", () => ShowLearningList(learningFilter)), Spoken("learn_records", ShowLearningRecords), Entry("返回王国", "home_return", () => ShowHome()) };
            Menu(KingdomScreen.LearningReward, "王国小帮手，完成啦！", fresh ? "+ 3 星 · " + (lastSaveSucceeded ? "发现已保存" : "暂未保存，请稍后重试") : "这份发现已经收藏，练习记录继续更新。", entries, "collection");
            view.RegionSummary("本轮练习", "独立完成 " + learning.State.independent + " 题\n提示后完成 " + learning.State.assisted + " 题\n其中使用选项 " + learning.State.selectionCompleted + " 题");
            var words = new List<string> { "learn_done" };
            if (!string.IsNullOrEmpty(learningFeedback)) words.Add(learningFeedback);
            words.Add(fresh ? "reward_new" : "reward_again");
            words.AddRange(new[] { "learn_independent", "n" + learning.State.independent, "learn_assisted", "n" + learning.State.assisted, "learn_selected", "n" + learning.State.selectionCompleted });
            if (oldStars < 9 && save.Progress.stars >= 9) words.Add("pet_unlock");
            if (save.Progress.LearningComplete) words.Add("learn_medal");
            words.Add(lastSaveSucceeded ? "reg_saved" : "save_failed"); words.Add("learn_after_set");
            voice.Say(words.ToArray()); audioService.Effect("reward"); learningFeedback = null;
        }
        private void CountSpeech(List<string> words, int count)
        {
            if (count <= 111) words.Add("n" + count);
            else { words.Add("learn_digits"); foreach (char digit in count.ToString(CultureInfo.InvariantCulture)) words.Add("n" + digit); }
        }
        private void ShowLearningRecords()
        {
            game = ""; var entries = new List<MenuEntry>();
            foreach (var lesson in content.lessons)
            {
                LearningLesson item = lesson;
                var records = save.Progress.learningRecords.FindAll(record => record.lessonId == item.id);
                if (records.Count == 0) continue;
                int independent = 0, assisted = 0, selected = 0, keyboard = 0;
                foreach (var record in records) { independent += record.independent; assisted += record.assisted; selected += record.selected; keyboard += record.keyboard; }
                var speech = new List<string> { item.title, "learn_independent" };
                CountSpeech(speech, independent); speech.Add("learn_assisted"); CountSpeech(speech, assisted);
                speech.Add("learn_selected"); CountSpeech(speech, selected); speech.Add("learn_keyboard_count"); CountSpeech(speech, keyboard);
                entries.Add(new MenuEntry(voice.Text(item.title).TrimEnd('。') + " · 独立 " + independent + " / 提示 " + assisted,
                    speech.ToArray(), () => ShowLearningLesson(item.id)));
            }
            entries.Add(Entry("返回智慧探险", "back", () => ShowLearningHub()));
            Menu(KingdomScreen.LearningRecords, "我的练习卡", "记录完成方式，不以速度评分。选择任务可以再练一组。", entries, "collection", entries.Count == 1 ? "learn_record_empty" : "learn_records");
        }
        private void ShowLearningEnding()
        {
            if (!save.Progress.LearningComplete) { ShowLearningHub(); return; }
            Action done = () => { save.Progress.learningEndingSeen = true; save.SaveProgress(); ShowLearningHub(); };
            Menu(KingdomScreen.LearningEnding, "王国智慧庆典", "计算、拼读、输入、检查——慢慢学会的小本领。", new List<MenuEntry> { Entry("回到智慧探险", "back", done) }, "collection");
            view.RegionSummary("王国智慧小帮手", voice.Text("learn_ending")); voice.Say("learn_ending");
        }
        private void OnLearningInputCommand(LearningInputCommand command)
        {
            if (!LearningScreen || learning == null || learning.Suspended) return;
            if (command == LearningInputCommand.Cancel) { Pause(); return; }
            if (command == LearningInputCommand.Read) { ReadLearning(); return; }
            if (command == LearningInputCommand.Help) { ShowLearningHelp(); return; }
            if (command == LearningInputCommand.Listen) { SpeakLearningQuestion(); return; }
            if (screen == KingdomScreen.LearningCandidates)
            {
                if (command == LearningInputCommand.Space || command == LearningInputCommand.Submit) Activate();
                else if (command == LearningInputCommand.Delete) DeleteLearning();
                return;
            }
            if (screen != KingdomScreen.LearningPlay)
            { if (command == LearningInputCommand.Submit || command == LearningInputCommand.Space) Activate(); return; }
            if (command == LearningInputCommand.Focus)
            { learningInputFocus = !learningInputFocus; RefreshLearningView(); voice.Say(learningInputFocus ? "learn_field" : "learn_controls"); if (!learningInputFocus) voice.Enqueue(false, null, choices[focus].speech); return; }
            if (command == LearningInputCommand.Delete) { DeleteLearning(); return; }
            if (!learningInputFocus) { if (command == LearningInputCommand.Submit || command == LearningInputCommand.Space) Activate(); return; }
            if (command == LearningInputCommand.Space)
            {
                if (learning.Question.kind == LearningKind.Chinese) OpenLearningCandidates();
                else if (learning.Question.kind == LearningKind.Keys || learning.Question.kind == LearningKind.Spelling) OnLearningLetter(' ');
                return;
            }
            if (command == LearningInputCommand.Submit)
            {
                if (learning.Question.kind == LearningKind.Chinese)
                {
                    if (learning.State.buffer.Length > 0) OpenLearningCandidates();
                    else { learningInputFocus = false; focus = choices.FindIndex(item => Array.IndexOf(item.speech, "learn_submit") >= 0); view.Focus(focus); RefreshLearningView(); voice.Say("learn_submit"); }
                }
                else SubmitLearning();
            }
        }
        private bool HandleLearningCommand(GameCommand command)
        {
            if (screen == KingdomScreen.LearningEnding && (command == GameCommand.Cancel || command == GameCommand.Pause)) { choices[0].activate(); return true; }
            if (screen == KingdomScreen.LearningIntro && (command == GameCommand.Cancel || command == GameCommand.Pause)) { choices[1].activate(); return true; }
            if (!LearningScreen) return false;
            if (command == GameCommand.Cancel || command == GameCommand.Pause) { Pause(); return true; }
            if (command == GameCommand.Help) { ShowLearningHelp(); return true; }
            if (command == GameCommand.Listen) { SpeakLearningQuestion(); return true; }
            if (command == GameCommand.Repeat) { ReadLearning(); return true; }
            if (command == GameCommand.Confirm || command == GameCommand.Interact)
            { OnLearningInputCommand(command == GameCommand.Interact ? LearningInputCommand.Space : LearningInputCommand.Submit); return true; }
            return false;
        }
        private bool NavigateLearning(Vector2 direction)
        {
            if (!LearningScreen) return false;
            if (screen == KingdomScreen.LearningPlay && direction.x != 0 && learningInputFocus) { MoveLearningCursor((int)direction.x); return true; }
            if (direction.x != 0) return true;
            if (screen == KingdomScreen.LearningPlay && learningInputFocus) { learningInputFocus = false; RefreshLearningView(); }
            return false;
        }
    }
}
