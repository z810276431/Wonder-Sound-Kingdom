using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WonderSound.Core
{
    public enum LearningKind { Math, Spelling, Tone, Keys, Chinese }
    public enum LearningTrack { Math, Pinyin, Typing }
    public enum MathOperation { Add, Subtract, Multiply, Divide }
    public enum LearningCheck { Empty, Incorrect, WrongTone, MissingTone, NeedsEdit, PartComplete, RoundComplete, Finished, Ignored }
    [Serializable] public sealed class LearningMathStep
    {
        public MathOperation operation;
        public int left, right;
        public bool usePrevious;
        public int Calculate(int previous)
        {
            int a = usePrevious ? previous : left;
            if (a < 0 || a > 100 || right < 0 || right > 100) throw new ArgumentException("Math operands out of range.");
            int answer;
            switch (operation)
            {
                case MathOperation.Add: answer = a + right; break;
                case MathOperation.Subtract: answer = a - right; break;
                case MathOperation.Multiply: if (a > 9 || right > 9) throw new ArgumentException("Multiplication exceeds table."); answer = a * right; break;
                case MathOperation.Divide: if (right == 0 || a % right != 0) throw new ArgumentException("Division must be exact and nonzero."); answer = a / right; break;
                default: throw new ArgumentException("Unknown operation.");
            }
            if (answer < 0 || answer > 100) throw new ArgumentException("Math result out of range.");
            return answer;
        }
    }
    [Serializable] public sealed class LearningWord
    {
        public string id, text, code, marked, speech, pronunciation;
    }
    [Serializable] public sealed class LearningQuestion
    {
        public string id, prompt, hint, feedback, model, answer, marked;
        public int version = 1;
        public LearningKind kind;
        public string[] syllables, examples;
        public LearningMathStep[] calculation;
        public string initial;
        public bool requireEdit;
        public int MathAnswer()
        {
            if (calculation == null || calculation.Length == 0 || calculation[0].usePrevious) throw new ArgumentException("Missing starting operation.");
            int value = 0; foreach (var step in calculation) value = step.Calculate(value); return value;
        }
        public void Validate(LearningWord[] words)
        {
            if (string.IsNullOrEmpty(id) || version < 1 || string.IsNullOrEmpty(prompt) || string.IsNullOrEmpty(hint) || string.IsNullOrEmpty(feedback) || !Enum.IsDefined(typeof(LearningKind), kind)) throw new ArgumentException("Incomplete learning question.");
            if (kind == LearningKind.Math && answer != MathAnswer().ToString(CultureInfo.InvariantCulture)) throw new ArgumentException("Math answer disagrees with operations.");
            if (kind == LearningKind.Spelling)
            {
                if (syllables == null || syllables.Length == 0) throw new ArgumentException("Missing syllables.");
                foreach (string value in syllables) { string code; int tone; if (!Pinyin.TryParse(value, out code, out tone)) throw new ArgumentException("Invalid syllable."); }
            }
            if (kind == LearningKind.Tone)
            {
                string code; int tone;
                if (!Pinyin.TryParse(answer, out code, out tone) || tone == 0 || string.IsNullOrEmpty(model)) throw new ArgumentException("Missing tone model.");
            }
            if (kind == LearningKind.Keys && (string.IsNullOrEmpty(answer) || answer.Length > 20)) throw new ArgumentException("Invalid key exercise.");
            if (kind == LearningKind.Chinese)
            {
                if (string.IsNullOrEmpty(answer) || answer.Length > 24) throw new ArgumentException("Invalid Chinese target.");
                foreach (char value in answer)
                {
                    if (value == '。' || value == '，') continue;
                    if (Array.Find(words, word => word.text.Length == 1 && word.text[0] == value) == null) throw new ArgumentException("Character cannot be typed: " + value);
                }
            }
        }
    }
    [Serializable] public sealed class LearningRound
    {
        public LearningTrack track;
        // Two distinct, fixed sets for each of three tiers. A saved set never changes on resume.
        public LearningQuestion[] variants;
    }
    [Serializable] public sealed class LearningLesson
    {
        public string id, region, title, description;
        public LearningRound[] rounds;
        public void Validate(LearningWord[] words)
        {
            if (!LearningIds.Valid(id) || !id.StartsWith("advanced-" + region + "-", StringComparison.Ordinal) || rounds == null || rounds.Length != 3) throw new ArgumentException("Invalid advanced lesson.");
            var ids = new HashSet<string>();
            foreach (var round in rounds)
            {
                if (!Enum.IsDefined(typeof(LearningTrack), round.track) || round.variants == null || round.variants.Length != 6) throw new ArgumentException("Expected three tiers with two sets.");
                foreach (var question in round.variants) { question.Validate(words); if (!ids.Add(question.id)) throw new ArgumentException("Duplicate question ID."); }
            }
        }
    }
    public static class LearningIds
    {
        public static readonly string[] Regions = { "forest", "music", "ocean", "castle", "friendship" };
        public static bool Valid(string id)
        { foreach (string region in Regions) for (int i = 1; i <= 3; i++) if (id == "advanced-" + region + "-" + i) return true; return false; }
    }
    public static class Pinyin
    {
        public static bool TryParse(string raw, out string code, out int tone)
        {
            code = ""; tone = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string value = raw.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormC);
            var result = new StringBuilder();
            const string vowels = "āáǎàēéěèīíǐìōóǒòūúǔùǖǘǚǜ";
            const string plain = "aaaaeeeeiiiioooouuuuvvvv";
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i]; int at = vowels.IndexOf(c);
                if (at >= 0) { if (tone != 0) return false; tone = at % 4 + 1; result.Append(plain[at]); }
                else if (c == 'ü') result.Append('v');
                else if (c >= 'a' && c <= 'z') result.Append(c);
                else if (c >= '1' && c <= '5' && i == value.Length - 1 && tone == 0) tone = c - '0';
                else return false;
            }
            code = result.ToString(); return code.Length > 0 && code.Length <= 12;
        }
        public static bool Matches(string raw, string expected, bool requireTone, out bool wrongTone)
        {
            string entered, target; int actualTone, targetTone; wrongTone = false;
            if (!TryParse(raw, out entered, out actualTone) || !TryParse(expected, out target, out targetTone) || entered != target) return false;
            wrongTone = actualTone != 0 && targetTone != 0 && actualTone != targetTone;
            return !wrongTone && (!requireTone || actualTone == targetTone);
        }
        public static bool MatchesSyllables(string raw, string[] expected, out bool wrongTone)
        {
            wrongTone = false;
            if (expected == null || expected.Length < 2 || string.IsNullOrEmpty(raw)) return false;
            if (raw.IndexOf(' ') < 0) return MatchSequence(raw, expected, 0, out wrongTone) && !wrongTone;
            string[] entered = raw.Split(new[] { ' ' }, StringSplitOptions.None);
            if (entered.Length != expected.Length) return false;
            bool spellingMatches = true;
            for (int i = 0; i < expected.Length; i++)
            {
                bool syllableWrongTone;
                bool matches = Matches(entered[i], expected[i], false, out syllableWrongTone);
                spellingMatches &= matches || syllableWrongTone;
                wrongTone |= syllableWrongTone;
            }
            wrongTone &= spellingMatches;
            return spellingMatches && !wrongTone;
        }
        private static bool MatchSequence(string raw, string[] expected, int index, out bool wrongTone)
        {
            wrongTone = false;
            if (index == expected.Length) return raw.Length == 0;
            // Segment against the task's fixed syllables; never guess or correct a spelling.
            for (int length = 1; length <= Math.Min(13, raw.Length); length++)
            {
                bool currentWrongTone, restWrongTone;
                if (!Matches(raw.Substring(0, length), expected[index], false, out currentWrongTone) && !currentWrongTone) continue;
                if (!MatchSequence(raw.Substring(length), expected, index + 1, out restWrongTone)) continue;
                wrongTone = currentWrongTone || restWrongTone; return true;
            }
            return false;
        }
    }
    [Serializable] public sealed class LearningCheckpoint
    {
        public string lessonId = "", questionId = "", buffer = "", draft = "", lastError = "";
        public int questionVersion, round, part, cursor, draftCursor, set;
        public int mathTier, pinyinTier, typingTier;
        public int mistakes, deletions, independent, assisted, selectionCompleted;
        public bool hinted, selected, candidates;
        public void Normalize()
        {
            mathTier = Clamp(mathTier, 0, 2); pinyinTier = Clamp(pinyinTier, 0, 2); typingTier = Clamp(typingTier, 0, 2); set = Clamp(set, 0, 1);
            if (buffer == null || buffer.Length > 32) buffer = "";
            if (draft == null || draft.Length > 24) draft = "";
            cursor = Clamp(cursor, 0, buffer.Length); draftCursor = Clamp(draftCursor, 0, draft.Length);
            mistakes = Clamp(mistakes, 0, 100); deletions = Clamp(deletions, 0, 100);
            independent = Clamp(independent, 0, 3); assisted = Clamp(assisted, 0, 3); selectionCompleted = Clamp(selectionCompleted, 0, 3);
        }
        private static int Clamp(int value, int minimum, int maximum) { return Math.Max(minimum, Math.Min(maximum, value)); }
    }
    [Serializable] public sealed class LearningRecord
    {
        public string lessonId, questionId, lastError;
        public int version, tier, independent, assisted, selected, keyboard, mistakes;
        public void Normalize()
        {
            tier = Math.Max(0, Math.Min(2, tier)); version = Math.Max(1, version);
            independent = Bound(independent); assisted = Bound(assisted); selected = Bound(selected); keyboard = Bound(keyboard); mistakes = Bound(mistakes);
        }
        public static int Bound(int value) { return Math.Max(0, Math.Min(999, value)); }
    }
    public sealed class LearningSession
    {
        public LearningLesson Lesson { get; private set; }
        public LearningCheckpoint State { get; private set; }
        public LearningWord[] Words { get; private set; }
        public bool Recovered { get; private set; }
        public bool Suspended { get; set; }
        public bool Finished { get { return State.round == Lesson.rounds.Length; } }
        public LearningQuestion Question { get { return Lesson.rounds[Math.Min(State.round, Lesson.rounds.Length - 1)].variants[Tier * 2 + State.set]; } }
        public int Tier { get { var track = Lesson.rounds[Math.Min(State.round, Lesson.rounds.Length - 1)].track; return track == LearningTrack.Math ? State.mathTier : track == LearningTrack.Pinyin ? State.pinyinTier : State.typingTier; } }
        public LearningSession(LearningLesson lesson, LearningWord[] words, LearningCheckpoint saved)
        {
            lesson.Validate(words); Lesson = lesson; Words = words;
            State = saved ?? new LearningCheckpoint { lessonId = lesson.id };
            State.Normalize();
            if (State.lessonId != lesson.id || State.round < 0 || State.round > lesson.rounds.Length)
            { State = new LearningCheckpoint { lessonId = lesson.id }; Recovered = true; }
            if (!Finished)
            {
                if (State.questionId != Question.id || State.questionVersion != Question.version)
                { Recovered = !string.IsNullOrEmpty(State.questionId); ResetQuestion(); }
                if (State.part < 0 || (Question.kind == LearningKind.Spelling ? State.part >= Question.syllables.Length : Question.kind == LearningKind.Math ? State.part >= Question.calculation.Length : State.part != 0)) { ResetQuestion(); Recovered = true; }
                if (!ValidDraft()) { ResetQuestion(); Recovered = true; }
                if (State.candidates && Candidates().Length == 0) State.candidates = false;
            }
        }
        private bool ValidDraft()
        {
            foreach (char c in State.buffer) if (!Allowed(c)) return false;
            foreach (char c in State.draft) if (c != '。' && c != '，' && Array.Find(Words, w => w.text.IndexOf(c) >= 0) == null) return false;
            return true;
        }
        private void ResetQuestion()
        {
            State.questionId = Question.id; State.questionVersion = Question.version;
            State.part = 0; State.buffer = Question.initial ?? ""; State.cursor = State.buffer.Length;
            State.draft = ""; State.draftCursor = 0; State.candidates = false;
            State.hinted = State.selected = false; State.mistakes = State.deletions = 0; State.lastError = "";
        }
        private bool Allowed(char c)
        {
            if (Question.kind == LearningKind.Math) return c >= '0' && c <= '9';
            if (c >= 'a' && c <= 'z') return true;
            if (Question.kind == LearningKind.Keys) return c == ' ';
            if (Question.kind == LearningKind.Chinese) return false;
            if (Question.kind == LearningKind.Spelling && c == ' ') return true;
            return "üāáǎàēéěèīíǐìōóǒòūúǔùǖǘǚǜ12345".IndexOf(c) >= 0;
        }
        public bool Insert(char raw, bool selection = false)
        {
            char c = char.ToLowerInvariant(raw);
            if (Suspended || Finished || State.candidates || !Allowed(c) || State.buffer.Length >= (Question.kind == LearningKind.Math ? 3 : 24)) return false;
            State.buffer = State.buffer.Insert(State.cursor, c.ToString()); State.cursor++;
            if (selection) State.selected = true;
            return true;
        }
        public string Backspace()
        {
            if (Suspended || Finished) return "";
            State.candidates = false;
            if (State.buffer.Length > 0)
            {
                if (State.cursor == 0) return "";
                string removed = State.buffer.Substring(State.cursor - 1, 1);
                State.buffer = State.buffer.Remove(--State.cursor, 1); State.deletions = Math.Min(100, State.deletions + 1); return removed;
            }
            if (Question.kind == LearningKind.Chinese && State.draftCursor > 0)
            {
                string removed = State.draft.Substring(State.draftCursor - 1, 1);
                State.draft = State.draft.Remove(--State.draftCursor, 1); State.deletions = Math.Min(100, State.deletions + 1); return removed;
            }
            return "";
        }
        public void MoveCursor(int direction)
        {
            if (Suspended || Finished || State.candidates) return;
            if (State.buffer.Length > 0 || Question.kind != LearningKind.Chinese) State.cursor = Math.Max(0, Math.Min(State.buffer.Length, State.cursor + direction));
            else State.draftCursor = Math.Max(0, Math.Min(State.draft.Length, State.draftCursor + direction));
        }
        public void ClearDraft()
        {
            if (Suspended || Finished) return;
            State.buffer = State.draft = ""; State.cursor = State.draftCursor = 0; State.candidates = false;
        }
        public void UseHint() { if (!Suspended && !Finished) State.hinted = true; }
        public LearningWord[] Candidates()
        {
            if (Finished || Question.kind != LearningKind.Chinese) return new LearningWord[0];
            string key = State.buffer.ToLowerInvariant().Replace('ü', 'v');
            var result = new List<LearningWord>(); foreach (var word in Words) if (word.code == key) result.Add(word);
            return result.ToArray();
        }
        public bool OpenCandidates()
        { if (Suspended || Finished || Question.kind != LearningKind.Chinese) return false; State.candidates = Candidates().Length > 0; return State.candidates; }
        public void CloseCandidates() { if (!Suspended) State.candidates = false; }
        public bool CommitCandidate(int index)
        {
            if (Suspended || Finished || !State.candidates) return false;
            var candidates = Candidates();
            if (index < 0 || index >= candidates.Length || State.draft.Length + candidates[index].text.Length > 24) return false;
            string text = candidates[index].text;
            State.draft = State.draft.Insert(State.draftCursor, text); State.draftCursor += text.Length;
            State.buffer = ""; State.cursor = 0; State.candidates = false; return true;
        }
        public bool InsertPunctuation(char c)
        {
            if (Suspended || Finished || Question.kind != LearningKind.Chinese || State.buffer.Length > 0 || State.candidates || (c != '。' && c != '，') || State.draft.Length >= 24) return false;
            State.draft = State.draft.Insert(State.draftCursor, c.ToString()); State.draftCursor++; return true;
        }
        public int CurrentMathAnswer()
        {
            int value = 0;
            for (int i = 0; i <= State.part; i++) value = Question.calculation[i].Calculate(value);
            return value;
        }
        public LearningCheck Check(IList<LearningRecord> records)
        {
            if (Suspended || Finished || State.candidates) return LearningCheck.Ignored;
            var question = Question; bool correct = false;
            string value = State.buffer;
            if (question.kind == LearningKind.Chinese) { if (value.Length > 0) return LearningCheck.Incorrect; value = State.draft; }
            if (string.IsNullOrEmpty(value)) return LearningCheck.Empty;
            switch (question.kind)
            {
                case LearningKind.Math:
                    int number; correct = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number == CurrentMathAnswer();
                    if (correct && State.part + 1 < question.calculation.Length) { State.part++; State.buffer = ""; State.cursor = 0; return LearningCheck.PartComplete; }
                    break;
                case LearningKind.Keys:
                    correct = value == question.answer;
                    if (correct && question.requireEdit && State.deletions == 0) return LearningCheck.NeedsEdit;
                    break;
                case LearningKind.Chinese: correct = value == question.answer; break;
                case LearningKind.Spelling:
                    bool wrong;
                    bool wholeWord = Pinyin.MatchesSyllables(value, question.syllables, out wrong);
                    if (wholeWord || wrong) correct = wholeWord;
                    else correct = Pinyin.Matches(value, question.syllables[State.part], false, out wrong);
                    if (wrong) return Error(LearningCheck.WrongTone);
                    if (correct && !wholeWord && State.part + 1 < question.syllables.Length) { State.part++; State.buffer = ""; State.cursor = 0; return LearningCheck.PartComplete; }
                    break;
                case LearningKind.Tone:
                    string code; int tone; Pinyin.TryParse(question.answer, out code, out tone);
                    if (value.Length == 1 && value[0] >= '1' && value[0] <= '5') correct = value[0] - '0' == tone;
                    else
                    {
                        string typed; int typedTone;
                        if (Pinyin.TryParse(value, out typed, out typedTone) && typed == code && typedTone == 0) return LearningCheck.MissingTone;
                        bool wrongTone; correct = Pinyin.Matches(value, question.answer, true, out wrongTone);
                        if (wrongTone) return Error(LearningCheck.WrongTone);
                    }
                    break;
            }
            if (!correct) return Error(LearningCheck.Incorrect);
            LearningRecord record = null;
            foreach (var item in records) if (item.lessonId == Lesson.id && item.questionId == question.id && item.version == question.version) { record = item; break; }
            if (record == null) { record = new LearningRecord { lessonId = Lesson.id, questionId = question.id, version = question.version, tier = Tier }; records.Add(record); }
            if (State.hinted) { record.assisted++; State.assisted++; } else { record.independent++; State.independent++; }
            if (State.selected) { record.selected++; State.selectionCompleted++; } else record.keyboard++;
            record.mistakes += State.mistakes; record.lastError = State.lastError; record.Normalize(); State.round++;
            if (!Finished) ResetQuestion();
            return Finished ? LearningCheck.Finished : LearningCheck.RoundComplete;
        }
        private LearningCheck Error(LearningCheck error)
        {
            State.mistakes = Math.Min(100, State.mistakes + 1);
            State.lastError = error == LearningCheck.WrongTone ? "tone" : Question.kind == LearningKind.Math ? "math" : Question.kind == LearningKind.Keys ? "key" : Question.kind == LearningKind.Chinese ? "character" : "spelling";
            return error;
        }
    }
}
