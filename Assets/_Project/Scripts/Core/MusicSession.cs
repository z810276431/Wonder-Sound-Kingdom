using System;

namespace WonderSound.Core
{
    public enum NoteResult { Ignored, Correct, TryAgain, RoundComplete, Finished }
    public sealed class MusicSession
    {
        private readonly int[][] sequences;
        public int Round { get; private set; }
        public int NoteIndex { get; private set; }
        public bool Listening { get; private set; }
        public bool Finished { get; private set; }
        public int[] Sequence { get { return (int[])sequences[Round].Clone(); } }
        public MusicSession(int[][] sequences, int round)
        {
            if (sequences == null || sequences.Length == 0) throw new ArgumentException("No melodies configured.");
            this.sequences = new int[sequences.Length][];
            for (int i = 0; i < sequences.Length; i++)
            {
                if (sequences[i] == null || sequences[i].Length == 0) throw new ArgumentException("Empty melody.");
                this.sequences[i] = (int[])sequences[i].Clone();
                foreach (int note in this.sequences[i]) if (note < 0 || note > 7) throw new ArgumentException("Invalid note.");
            }
            Round = Math.Max(0, Math.Min(sequences.Length - 1, round));
            Listening = true;
        }
        public void BeginListening() { if (!Finished) { Listening = true; NoteIndex = 0; } }
        public void EndListening() { if (!Finished) Listening = false; }
        public NoteResult Play(int note)
        {
            if (Finished || Listening || note < 0 || note > 7) return NoteResult.Ignored;
            if (sequences[Round][NoteIndex] != note) { NoteIndex = 0; return NoteResult.TryAgain; }
            NoteIndex++;
            if (NoteIndex < sequences[Round].Length) return NoteResult.Correct;
            if (Round == sequences.Length - 1) { Finished = true; return NoteResult.Finished; }
            Round++;
            NoteIndex = 0;
            Listening = true;
            return NoteResult.RoundComplete;
        }
    }

    public sealed class AnimalSession
    {
        private readonly string[] answers;
        public int Round { get; private set; }
        public bool Finished { get { return Round == answers.Length; } }
        public string Answer { get { return Finished ? "" : answers[Round]; } }
        public AnimalSession(string[] answers, int round)
        {
            if (answers == null || answers.Length == 0) throw new ArgumentException("No animal questions.");
            this.answers = (string[])answers.Clone();
            Round = Math.Max(0, Math.Min(answers.Length - 1, round));
        }
        public bool Choose(string animal)
        {
            if (Finished || animal != Answer) return false;
            Round++;
            return true;
        }
    }
}
