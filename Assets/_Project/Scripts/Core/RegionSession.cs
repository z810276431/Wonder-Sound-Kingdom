using System;
using System.Collections.Generic;

namespace WonderSound.Core
{
    public enum RegionTask { Map, Password, Pairs, Quiz, Order, Clues, Invitation, Sharing, Turns, Bridge, Music }
    [Serializable] public sealed class SoundSequence { public int[] values; }
    [Serializable] public sealed class RegionQuestion { public string prompt; public string[] options; public int answer; public string feedback; }
    [Serializable]
    public sealed class RegionLevel
    {
        public string id, title, goal, material;
        public RegionTask task;
        public ForestLevelData map;
        public GridPoint[] targets;
        public string[] sounds;
        public SoundSequence[] sequences;
        public string[] cards;
        public RegionQuestion[] questions;
        public string[] options;
        public string[] clues;
        public int answer;
        public void Validate()
        {
            if (!PlayerSaveData.ValidReward(id) || string.IsNullOrEmpty(title) || string.IsNullOrEmpty(goal) || !Enum.IsDefined(typeof(RegionTask), task)) throw new ArgumentException("Invalid region level.");
            if (task == RegionTask.Map)
            {
                if (map == null || targets == null || targets.Length == 0 || sounds == null || sounds.Length != targets.Length) throw new ArgumentException("Missing map targets.");
                map.Validate();
                var unique = new HashSet<GridPoint>();
                foreach (GridPoint target in targets)
                {
                    if (!unique.Add(target) || target == map.start) throw new ArgumentException("Duplicate or starting target.");
                    for (int y = 0; y < map.height; y++) for (int x = 0; x < map.width; x++)
                    {
                        var point = new GridPoint(x, y);
                        if (map.IsWalkable(point) && PathFinder.Find(map, point, target) == null) throw new ArgumentException("Unreachable ocean target.");
                    }
                }
            }
            if (task == RegionTask.Password || task == RegionTask.Order || task == RegionTask.Music)
            {
                if (sequences == null || sequences.Length == 0) throw new ArgumentException("Missing sequences.");
                foreach (var sequence in sequences)
                {
                    if (sequence.values == null || sequence.values.Length == 0) throw new ArgumentException("Empty sequence.");
                    foreach (int value in sequence.values)
                        if (value < 0 || value >= (task == RegionTask.Music ? 8 : options.Length)) throw new ArgumentException("Invalid sequence item.");
                    if (task == RegionTask.Order && new HashSet<int>(sequence.values).Count != sequence.values.Length) throw new ArgumentException("Repeated story event.");
                }
            }
            if (task == RegionTask.Pairs)
            {
                if (cards == null || cards.Length < 4 || cards.Length > 6) throw new ArgumentException("Invalid cards.");
                var counts = new Dictionary<string, int>();
                foreach (string card in cards) { if (string.IsNullOrEmpty(card)) throw new ArgumentException("Empty card."); if (!counts.ContainsKey(card)) counts[card] = 0; counts[card]++; }
                foreach (int count in counts.Values) if (count != 2) throw new ArgumentException("Cards must form pairs.");
            }
            if (task == RegionTask.Quiz)
            {
                if (questions == null || questions.Length == 0) throw new ArgumentException("Missing questions.");
                foreach (var q in questions) if (q.options == null || q.answer < 0 || q.answer >= q.options.Length) throw new ArgumentException("Invalid answer.");
            }
            if (task == RegionTask.Clues && (clues == null || clues.Length != 2 || options == null || answer < 0 || answer >= options.Length)) throw new ArgumentException("Invalid clues.");
        }
    }
    [Serializable]
    public sealed class RegionDefinition
    {
        public string id, title, intro, leaf, medal;
        public RegionLevel[] levels;
        public void Validate()
        {
            if (!PlayerSaveData.IsRegion(id) || levels == null || levels.Length != 5) throw new ArgumentException("Expected five regional levels.");
            for (int i = 0; i < levels.Length; i++) { if (levels[i].id != id + "-" + (i + 1)) throw new ArgumentException("Invalid level order."); levels[i].Validate(); }
        }
    }
    [Serializable]
    public sealed class RegionCheckpoint
    {
        public int stage, x, y, branch = -1, clues;
        public bool finished;
        public List<int> matched = new List<int>();
    }
    [Serializable]
    public sealed class RegionProgress
    {
        public int level = -1;
        public bool introSeen;
        public RegionCheckpoint checkpoint;
        public void Normalize()
        {
            if (level < -1 || level > 4 || checkpoint == null) { level = -1; checkpoint = null; }
        }
    }
    public enum RegionResult { Ignored, Blocked, Changed, Retry, StageComplete, Finished }

    // The three regions use a small, explicit set of tasks; services and UI never decide answers.
    public sealed class RegionSession
    {
        public RegionLevel Level { get; private set; }
        public RegionCheckpoint State { get; private set; }
        public bool RestoredSafely { get; private set; }
        public bool Suspended { get; set; }
        public readonly List<int> Input = new List<int>();
        public int FirstCard { get; private set; }
        public int SecondCard { get; private set; }
        public bool Mismatch { get { return SecondCard >= 0; } }
        public GridPoint Position { get { return new GridPoint(State.x, State.y); } }
        public int[] Sequence { get { return (int[])Level.sequences[Math.Min(State.stage, Level.sequences.Length - 1)].values.Clone(); } }
        public RegionSession(RegionLevel level, RegionCheckpoint saved = null)
        {
            level.Validate(); Level = level; FirstCard = SecondCard = -1;
            State = saved ?? Fresh();
            RestoredSafely = ValidState();
            if (!RestoredSafely) State = Fresh();
        }
        private RegionCheckpoint Fresh()
        {
            return new RegionCheckpoint { x = Level.task == RegionTask.Map ? Level.map.start.x : 0, y = Level.task == RegionTask.Map ? Level.map.start.y : 0 };
        }
        private bool ValidState()
        {
            if (State.stage < 0 || State.branch < -1 || State.matched == null || State.clues < 0 || State.clues > 3) return false;
            int end = 1;
            switch (Level.task)
            {
                case RegionTask.Map:
                    end = Level.targets.Length;
                    if (!Level.map.IsWalkable(Position)) return false;
                    if (State.stage < end && Position == Level.targets[State.stage]) return false;
                    break;
                case RegionTask.Password: end = Level.sequences.Length + (Level.id == "ocean-5" ? 1 : 0); break;
                case RegionTask.Order: end = 1; break;
                case RegionTask.Pairs:
                    end = Level.cards.Length / 2;
                    var counts = new Dictionary<string, int>(); var seen = new HashSet<int>();
                    foreach (int i in State.matched)
                    {
                        if (i < 0 || i >= Level.cards.Length || !seen.Add(i)) return false;
                        string card = Level.cards[i]; if (!counts.ContainsKey(card)) counts[card] = 0; counts[card]++;
                    }
                    foreach (int count in counts.Values) if (count != 2) return false;
                    if (State.matched.Count != State.stage * 2) return false;
                    break;
                case RegionTask.Quiz: end = Level.questions.Length; break;
                case RegionTask.Clues: end = 2; if (State.stage > 0 && State.clues != 3) return false; break;
                case RegionTask.Invitation: end = 1; if (State.branch > 2 || (State.stage > 0 && State.branch < 0)) return false; break;
                case RegionTask.Sharing: end = 1; if (State.branch > 1 || (State.stage > 0 && State.branch < 0)) return false; break;
                case RegionTask.Turns: end = 3; if (State.branch > 2 || (State.stage > 0 && State.branch < 0)) return false; break;
                case RegionTask.Bridge: end = 6; break;
                case RegionTask.Music: end = 2; if (State.branch >= Level.sequences.Length || (State.stage > 0 && State.branch < 0)) return false; break;
            }
            return State.stage <= end && State.finished == (State.stage == end);
        }
        private bool CanAct { get { return !Suspended && !State.finished; } }
        private RegionResult Advance(int end)
        {
            State.stage++;
            State.finished = State.stage == end;
            return State.finished ? RegionResult.Finished : RegionResult.StageComplete;
        }
        public RegionResult Move(GridPoint direction)
        {
            if (!CanAct || Level.task != RegionTask.Map || Math.Abs(direction.x) + Math.Abs(direction.y) != 1) return RegionResult.Ignored;
            GridPoint next = Position + direction;
            if (!Level.map.IsWalkable(next)) return RegionResult.Blocked;
            State.x = next.x; State.y = next.y;
            return next == Level.targets[State.stage] ? Advance(Level.targets.Length) : RegionResult.Changed;
        }
        public RegionResult Add(int value)
        {
            if (!CanAct || (Level.task != RegionTask.Password && Level.task != RegionTask.Order) || State.stage >= Level.sequences.Length || value < 0 || value >= Level.options.Length || Input.Count >= Sequence.Length) return RegionResult.Ignored;
            if (Level.task == RegionTask.Order && Input.Contains(value)) return RegionResult.Ignored;
            Input.Add(value); return RegionResult.Changed;
        }
        public void Undo() { if (CanAct && Input.Count > 0) Input.RemoveAt(Input.Count - 1); }
        public void ClearInput() { if (CanAct) Input.Clear(); }
        public RegionResult Submit()
        {
            if (!CanAct || (Level.task != RegionTask.Password && Level.task != RegionTask.Order) || State.stage >= Level.sequences.Length || Input.Count != Sequence.Length) return RegionResult.Ignored;
            int[] target = Sequence;
            for (int i = 0; i < target.Length; i++) if (Input[i] != target[i]) { Input.Clear(); return RegionResult.Retry; }
            Input.Clear(); return Advance(Level.sequences.Length + (Level.id == "ocean-5" ? 1 : 0));
        }
        public RegionResult Flip(int index)
        {
            if (!CanAct || Level.task != RegionTask.Pairs || Mismatch || index < 0 || index >= Level.cards.Length || State.matched.Contains(index)) return RegionResult.Ignored;
            if (FirstCard == index) return RegionResult.Changed;
            if (FirstCard < 0) { FirstCard = index; return RegionResult.Changed; }
            if (Level.cards[FirstCard] != Level.cards[index]) { SecondCard = index; return RegionResult.Retry; }
            State.matched.Add(FirstCard); State.matched.Add(index); FirstCard = -1;
            return Advance(Level.cards.Length / 2);
        }
        public void CoverCards() { FirstCard = SecondCard = -1; }
        public int MatchingCard()
        {
            if (Level.task != RegionTask.Pairs) return -1;
            int first = FirstCard;
            if (first < 0) for (int i = 0; i < Level.cards.Length; i++) if (!State.matched.Contains(i)) { first = i; break; }
            for (int i = 0; i < Level.cards.Length; i++) if (i != first && !State.matched.Contains(i) && Level.cards[i] == Level.cards[first]) return i;
            return -1;
        }
        public void HearClue(int index) { if (CanAct && Level.task == RegionTask.Clues && index >= 0 && index < 2) State.clues |= 1 << index; }
        public RegionResult Choose(int index)
        {
            if (!CanAct || index < 0) return RegionResult.Ignored;
            switch (Level.task)
            {
                case RegionTask.Quiz:
                    var q = Level.questions[State.stage]; if (index >= q.options.Length) return RegionResult.Ignored;
                    return index == q.answer ? Advance(Level.questions.Length) : RegionResult.Retry;
                case RegionTask.Clues:
                    if (State.stage != 0 || State.clues != 3 || index >= Level.options.Length) return RegionResult.Ignored;
                    return index == Level.answer ? Advance(2) : RegionResult.Retry;
                case RegionTask.Invitation:
                case RegionTask.Sharing:
                case RegionTask.Turns:
                    if (State.branch >= 0 || index >= (Level.task == RegionTask.Sharing ? 2 : 3)) return RegionResult.Ignored;
                    State.branch = index; return RegionResult.Changed;
                case RegionTask.Bridge:
                    if (index > 2) return RegionResult.Ignored;
                    return index == State.stage % 3 ? Advance(6) : RegionResult.Retry;
                case RegionTask.Music:
                    if (State.branch >= 0 || index >= Level.sequences.Length) return RegionResult.Ignored;
                    State.branch = index; return RegionResult.Changed;
            }
            return RegionResult.Ignored;
        }
        public RegionResult ConfirmStep()
        {
            if (!CanAct) return RegionResult.Ignored;
            if (Level.task == RegionTask.Password && State.stage == Level.sequences.Length && Level.id == "ocean-5") return Advance(State.stage + 1);
            if (Level.task == RegionTask.Clues && State.stage == 1) return Advance(2);
            if ((Level.task == RegionTask.Invitation || Level.task == RegionTask.Sharing) && State.branch >= 0) return Advance(1);
            if (Level.task == RegionTask.Turns && State.branch >= 0) return Advance(3);
            if (Level.task == RegionTask.Music && State.stage == 1) return Advance(2);
            return RegionResult.Ignored;
        }
        public void CompleteMusic(MusicSession music)
        {
            if (CanAct && Level.task == RegionTask.Music && State.branch >= 0 && State.stage == 0 && music != null && music.Finished)
            {
                int[] expected = Level.sequences[State.branch].values, actual = music.Sequence;
                if (expected.Length != actual.Length) return;
                for (int i = 0; i < expected.Length; i++) if (actual[i] != expected[i]) return;
                State.stage = 1;
            }
        }
    }
}
