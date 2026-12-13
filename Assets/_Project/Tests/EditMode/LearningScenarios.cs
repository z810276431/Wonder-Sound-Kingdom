using System;
using System.Collections.Generic;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class LearningScenarios
    {
        private static void Check(bool condition, string message) { CoreScenarios.Require(condition, message); }
        public static void SolveQuestion(LearningSession session, IList<LearningRecord> records)
        {
            LearningQuestion question = session.Question;
            if (question.kind == LearningKind.Chinese)
            {
                foreach (char c in question.answer)
                {
                    if (c == '。' || c == '，') { Check(session.InsertPunctuation(c), "Punctuation rejected."); continue; }
                    LearningWord word = Array.Find(session.Words, item => item.text == c.ToString());
                    foreach (char letter in word.code) Check(session.Insert(letter), "Composition key rejected.");
                    Check(session.OpenCandidates(), "No Chinese candidate.");
                    int index = Array.FindIndex(session.Candidates(), item => item.text == c.ToString());
                    Check(session.CommitCandidate(index), "Candidate commit failed.");
                }
                Check(session.State.draft == question.answer, "Chinese text differs.");
            }
            else
            {
                session.ClearDraft();
                string answer = question.kind == LearningKind.Math ? session.CurrentMathAnswer().ToString() : question.kind == LearningKind.Spelling ? question.syllables[session.State.part] : question.answer;
                foreach (char c in answer) Check(session.Insert(c), "Answer character rejected.");
                if (question.requireEdit) { session.Backspace(); session.Insert(answer[answer.Length - 1]); }
            }
            LearningCheck result = session.Check(records);
            Check(result == LearningCheck.PartComplete || result == LearningCheck.RoundComplete || result == LearningCheck.Finished, question.id + " cannot finish: " + result);
        }
        public static void CompleteAll(LearningLesson[] lessons, LearningWord[] words)
        {
            Check(lessons.Length == 15 && words.Length >= 40, "Missing advanced content.");
            var ids = new HashSet<string>();
            foreach (var lesson in lessons)
            {
                lesson.Validate(words); Check(ids.Add(lesson.id), "Duplicate lesson.");
                for (int tier = 0; tier < 3; tier++) for (int set = 0; set < 2; set++)
                {
                    var state = new LearningCheckpoint { lessonId = lesson.id, mathTier = tier, pinyinTier = tier, typingTier = tier, set = set };
                    var session = new LearningSession(lesson, words, state); var records = new List<LearningRecord>(); int guard = 20;
                    while (!session.Finished && --guard > 0)
                    {
                        SolveQuestion(session, records);
                        session = new LearningSession(lesson, words, session.State);
                        Check(!session.Recovered, "Valid checkpoint failed to restore: " + lesson.id);
                    }
                    Check(session.Finished && records.Count == 3, "Lesson did not record three questions.");
                    Check(session.Check(records) == LearningCheck.Ignored && records.Count == 3, "Repeated finish changed records.");
                }
            }
        }
        public static void PinyinAndEditing(LearningLesson[] lessons, LearningWord[] words)
        {
            bool wrong;
            Check(Pinyin.Matches("NV3", "nǚ", true, out wrong), "v/diaeresis equivalence missing.");
            Check(!Pinyin.Matches("nu3", "nv3", true, out wrong), "nu and nü were conflated.");
            Check(Pinyin.Matches("yu3", "yǔ", true, out wrong), "yu spelling rejected.");
            Check(!Pinyin.Matches("yv3", "yu3", false, out wrong), "yu was rewritten to yv.");
            Check(Pinyin.Matches("nü", "nv3", false, out wrong), "Unmarked spelling rejected.");
            Check(!Pinyin.Matches("ma", "ma5", true, out wrong), "Missing tone treated as neutral.");
            Check(!Pinyin.Matches("ma2", "ma3", true, out wrong) && wrong, "Wrong tone not distinguished.");
            Check(!Pinyin.Matches("ma33", "ma3", false, out wrong), "Malformed multiple tones accepted.");
            var lesson = Array.Find(lessons, item => item.id == "advanced-castle-3");
            var session = new LearningSession(lesson, words, null);
            foreach (char c in "shi") session.Insert(c);
            Check(session.OpenCandidates(), "No shi candidates.");
            Check(session.Candidates().Length >= 3 && session.Candidates()[0].text != session.Question.answer, "Candidate teaching leaks first answer.");
            Check(session.CommitCandidate(Array.FindIndex(session.Candidates(), item => item.text == "石")), "Cannot type stone.");
            Check(session.State.round == 0 && session.State.draft == "石", "Selecting a character submitted the task.");
            session.Insert('m'); Check(session.Backspace() == "m" && session.State.draft == "石", "Composition deletion removed Chinese text.");
            Check(session.Backspace() == "石" && session.State.draft.Length == 0, "Chinese deletion failed.");
            foreach (char c in "zzzz") session.Insert(c);
            Check(!session.OpenCandidates() && session.State.buffer == "zzzz", "Unknown input auto-corrected.");
            session.ClearDraft(); session.Insert('n'); session.Insert('i'); session.OpenCandidates();
            var reloaded = new LearningSession(lesson, words, session.State);
            Check(reloaded.State.candidates && reloaded.Candidates().Length > 0, "Candidates could not be regenerated.");
            session.Suspended = true; Check(!session.Insert('a') && !session.CommitCandidate(0) && session.Backspace() == "", "Paused typing changed state.");
        }
        public static void WholeWordSpelling(LearningLesson[] lessons, LearningWord[] words)
        {
            foreach (var lesson in lessons) for (int tier = 0; tier < 3; tier++) for (int set = 0; set < 2; set++)
                for (int round = 0; round < lesson.rounds.Length; round++)
                {
                    var question = lesson.rounds[round].variants[tier * 2 + set];
                    if (question.kind != LearningKind.Spelling) continue;
                    foreach (bool spaced in new[] { false, true }) foreach (bool numbered in new[] { false, true })
                    {
                        var session = new LearningSession(lesson, words, new LearningCheckpoint { lessonId = lesson.id, round = round, pinyinTier = tier, set = set });
                        string answer = "";
                        foreach (string syllable in question.syllables)
                        {
                            string code; int tone; Pinyin.TryParse(syllable, out code, out tone);
                            if (spaced && answer.Length > 0) answer += " ";
                            answer += numbered ? syllable : code.ToUpperInvariant();
                        }
                        foreach (char c in answer) Check(session.Insert(c), "Whole-word character rejected: " + question.id);
                        session = new LearningSession(lesson, words, session.State);
                        Check(!session.Recovered && session.State.buffer == answer.ToLowerInvariant(), "Whole-word draft lost on restore.");
                        var records = new List<LearningRecord>();
                        LearningCheck result = session.Check(records);
                        Check(result == (round == 2 ? LearningCheck.Finished : LearningCheck.RoundComplete) && records.Count == 1,
                            "Whole-word spelling rejected: " + question.id + " / " + answer + " / " + result);
                    }
                }
            var forest = Array.Find(lessons, item => item.id == "advanced-forest-3");
            var exercise = new LearningSession(forest, words, null); var practice = new List<LearningRecord>();
            foreach (char c in "xiao niao4") Check(exercise.Insert(c), "Wrong-tone input rejected.");
            Check(exercise.Check(practice) == LearningCheck.WrongTone && exercise.State.part == 0 && exercise.State.buffer == "xiao niao4" && practice.Count == 0, "Wrong tone advanced or discarded a word.");
            exercise.ClearDraft(); foreach (char c in "xiao niao extra") exercise.Insert(c);
            Check(exercise.Check(practice) == LearningCheck.Incorrect && exercise.State.part == 0, "Extra syllables accepted.");
            exercise.ClearDraft(); foreach (char c in "xiaonio") exercise.Insert(c);
            Check(exercise.Check(practice) == LearningCheck.Incorrect && exercise.State.part == 0, "Misspelled word accepted.");
            exercise.ClearDraft(); foreach (char c in "xiao") exercise.Insert(c);
            Check(exercise.Check(practice) == LearningCheck.PartComplete && exercise.State.part == 1, "Single-syllable progress changed.");
            exercise = new LearningSession(forest, words, exercise.State);
            foreach (char c in "niǎo") Check(exercise.Insert(c), "Marked syllable rejected.");
            Check(exercise.Check(practice) == LearningCheck.RoundComplete && practice.Count == 1, "Remaining syllable failed after resume.");
        }
        public static void SavesRecordsAndRewards(LearningLesson[] lessons, LearningWord[] words)
        {
            var lesson = Array.Find(lessons, item => item.id == "advanced-forest-2");
            var session = new LearningSession(lesson, words, null); var records = new List<LearningRecord>();
            session.Insert('9'); Check(session.Check(records) == LearningCheck.Incorrect && session.State.buffer == "9", "Wrong math input discarded.");
            session.UseHint(); session.ClearDraft(); foreach (char c in session.CurrentMathAnswer().ToString()) session.Insert(c, true);
            Check(session.Check(records) == LearningCheck.PartComplete, "Two-step first answer not saved.");
            Check(records.Count == 0 && session.State.hinted && session.State.selected, "First step recorded independently.");
            session = new LearningSession(lesson, words, session.State); SolveQuestion(session, records);
            Check(records.Count == 1 && records[0].assisted == 1 && records[0].selected == 1 && records[0].keyboard == 0, "Assisted selection counted as keyboard mastery.");
            session.State.questionVersion = 999; session.State.buffer = "9";
            session = new LearningSession(lesson, words, session.State);
            Check(session.Recovered && session.State.round == 1 && session.State.buffer.Length == 0, "Content version recovery lost completed rounds.");
            var save = new PlayerSaveData();
            foreach (string region in new[] { "forest", "ocean", "castle", "friendship" }) for (int i = 1; i <= 5; i++) save.Award(region + "-" + i);
            save.Award("animal"); save.Award("concert"); Check(save.KingdomComplete && save.stars == 66, "Old ending changed.");
            foreach (var item in lessons) { Check(save.Award(item.id), "Advanced reward rejected."); Check(!save.Award(item.id), "Repeated reward granted."); }
            Check(save.stars == 111 && save.LearningComplete && save.KingdomComplete, "Expected 111 stars and independent endings.");
            Check(!save.Award("advanced-forest-4"), "Out-of-range reward accepted.");
            save.learning.Add(new LearningCheckpoint { lessonId = lesson.id, buffer = "7", cursor = 1 });
            save.learning.Add(new LearningCheckpoint { lessonId = "advanced-castle-3", buffer = "sh", cursor = 2 });
            save.activeGame = "learning"; save.activeLesson = lesson.id; save.Normalize();
            Check(save.learning.Count == 2 && save.learning[1].buffer == "sh", "Tasks did not retain independent drafts.");
        }
    }
}
