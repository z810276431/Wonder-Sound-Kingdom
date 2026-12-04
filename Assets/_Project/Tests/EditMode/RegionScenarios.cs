using System;
using System.Collections.Generic;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class RegionScenarios
    {
        private static void Require(bool value, string message) { CoreScenarios.Require(value, message); }
        public static void Complete(RegionLevel level)
        {
            var session = new RegionSession(level);
            switch (level.task)
            {
                case RegionTask.Map:
                    while (!session.State.finished)
                    {
                        var route = PathFinder.Find(level.map, session.Position, level.targets[session.State.stage]);
                        Require(route != null && route.Count > 0, "Map cannot advance.");
                        foreach (var point in route) session.Move(new GridPoint(point.x - session.Position.x, point.y - session.Position.y));
                        session = new RegionSession(level, session.State);
                        Require(session.RestoredSafely, "Map checkpoint did not restore.");
                    }
                    break;
                case RegionTask.Password: case RegionTask.Order:
                    foreach (var sequence in level.sequences)
                    {
                        session.Add(sequence.values[0]); session.Undo(); Require(session.Input.Count == 0, "Undo failed.");
                        session.Add(sequence.values[0]); session.ClearInput(); Require(session.Input.Count == 0, "Clear failed.");
                        Require(session.Submit() == RegionResult.Ignored, "Incomplete sequence accepted.");
                        foreach (int i in sequence.values) session.Add(i);
                        Require(session.Submit() != RegionResult.Retry, "Correct sequence rejected.");
                        session = new RegionSession(level, session.State);
                        Require(session.RestoredSafely, "Sequence checkpoint lost.");
                    }
                    if (!session.State.finished) session.ConfirmStep();
                    break;
                case RegionTask.Pairs:
                    session.Flip(0); session.Flip(0);
                    Require(session.State.stage == 0 && session.State.matched.Count == 0, "Self pair accepted.");
                    int different = Array.FindIndex(level.cards, item => item != level.cards[0]);
                    Require(session.Flip(different) == RegionResult.Retry && session.Mismatch, "Mismatch not retained.");
                    Require(session.Flip(2) == RegionResult.Ignored, "Mismatch allowed a third card.");
                    session.CoverCards();
                    for (int i = 0; i < level.cards.Length; i++)
                    {
                        if (session.State.matched.Contains(i)) continue;
                        session.Flip(i); int mate = session.MatchingCard(); Require(mate != i && mate >= 0, "No matching hint.");
                        session.Flip(mate); session = new RegionSession(level, session.State);
                        Require(session.FirstCard == -1 && session.RestoredSafely, "Pair restore failed.");
                    }
                    break;
                case RegionTask.Quiz:
                    foreach (var question in level.questions)
                    {
                        int stage = session.State.stage;
                        Require(session.Choose((question.answer + 1) % question.options.Length) == RegionResult.Retry, "Wrong answer advanced.");
                        Require(session.State.stage == stage, "Wrong answer lost progress.");
                        session.Choose(question.answer); session = new RegionSession(level, session.State);
                    }
                    break;
                case RegionTask.Clues:
                    Require(session.Choose(level.answer) == RegionResult.Ignored, "Skipped unheard clues.");
                    session.HearClue(0); session.HearClue(1);
                    Require(session.Choose(0) == RegionResult.Retry, "Wrong box accepted.");
                    session.Choose(level.answer); session = new RegionSession(level, session.State); session.ConfirmStep();
                    break;
                case RegionTask.Invitation: case RegionTask.Sharing: case RegionTask.Turns:
                    for (int branch = 0; branch < (level.task == RegionTask.Sharing ? 2 : 3); branch++)
                    {
                        session = new RegionSession(level); session.Choose(branch);
                        Require(session.Choose((branch + 1) % 2) == RegionResult.Ignored, "Branch changed after confirmation.");
                        int turns = level.task == RegionTask.Turns ? 3 : 1;
                        for (int i = 0; i < turns; i++) { session = new RegionSession(level, session.State); session.ConfirmStep(); }
                        Require(session.State.finished, "Dialogue branch cannot finish.");
                    }
                    break;
                case RegionTask.Bridge:
                    for (int i = 0; i < 6; i++)
                    {
                        Require(session.Choose((i + 1) % 3) == RegionResult.Retry, "Out of order bridge step accepted.");
                        session.Choose(i % 3); session = new RegionSession(level, session.State);
                    }
                    break;
                case RegionTask.Music:
                    for (int branch = 0; branch < level.sequences.Length; branch++)
                    {
                        session = new RegionSession(level); session.Choose(branch);
                        var music = new MusicSession(new[] { level.sequences[branch].values }, 0);
                        session.CompleteMusic(music); Require(session.State.stage == 0, "Incomplete music accepted.");
                        music.EndListening(); foreach (int note in music.Sequence) music.Play(note);
                        session.CompleteMusic(music); session = new RegionSession(level, session.State);
                        Require(session.State.stage == 1 && session.RestoredSafely, "Completed music did not persist.");
                        session.ConfirmStep(); Require(session.State.finished, "Celebration did not finish.");
                    }
                    break;
            }
            Require(session.State.finished, level.id + " cannot finish.");
            Require(session.ConfirmStep() == RegionResult.Ignored && session.Choose(0) == RegionResult.Ignored, "Finished task can advance again.");
            Require(new RegionSession(level, session.State).RestoredSafely, "Completed checkpoint rejected.");
        }
        public static void InterruptedAndCorruptStates(RegionDefinition[] regions)
        {
            foreach (var region in regions) foreach (var level in region.levels)
            {
                var game = new RegionSession(level); game.Suspended = true;
                Require(game.Choose(0) == RegionResult.Ignored && game.ConfirmStep() == RegionResult.Ignored && game.Move(PathFinder.Up) == RegionResult.Ignored && game.Add(0) == RegionResult.Ignored && game.Flip(0) == RegionResult.Ignored, "Paused input mutated state.");
                var corrupt = new RegionCheckpoint { stage = 999, finished = true };
                game = new RegionSession(level, corrupt); Require(!game.RestoredSafely && game.State.stage == 0 && !game.State.finished, "Invalid progress not reset.");
            }
            var pairs = new RegionSession(regions[1].levels[0], new RegionCheckpoint { stage = 1, matched = new List<int> { 0, 1 } });
            Require(!pairs.RestoredSafely, "Mismatched pair restored as complete.");
            var password = new RegionSession(regions[0].levels[3]); password.Add(2); password.Add(2);
            Require(password.Submit() == RegionResult.Retry && password.State.stage == 0 && password.Input.Count == 0, "Wrong password advanced or wasn't reset.");
            password.Add(0); password.Add(1); password.Submit(); password.Add(2);
            var restored = new RegionSession(password.Level, password.State);
            Require(restored.State.stage == 1 && restored.Input.Count == 0, "Password recovery lost completed round.");
        }
        public static void RewardAndRegionIsolation(RegionDefinition[] regions)
        {
            var save = new PlayerSaveData { concertRound = 1, animalRound = 2, storyCompleted = true };
            foreach (string id in new[] { "forest-1", "forest-2", "forest-3", "forest-4", "forest-5", "animal", "concert" }) Require(save.Award(id), "Original reward rejected.");
            foreach (var region in regions)
            {
                foreach (var level in region.levels) { Require(save.Award(level.id), "New reward rejected."); Require(!save.Award(level.id), "Duplicate reward granted."); }
                Require(save.RegionComplete(region.id), "Region leaf absent.");
            }
            Require(save.stars == 66 && save.KingdomComplete, "Total rewards/ending incorrect.");
            Require(!save.Award("unknown") && !save.Award("ocean-6"), "Unknown reward granted.");
            save.Region("ocean").level = 0; save.Region("ocean").checkpoint = new RegionCheckpoint { x = 1 };
            save.Region("friendship").level = 4; save.Region("friendship").checkpoint = new RegionCheckpoint { branch = 2 };
            save.activeGame = "friendship"; save.Normalize();
            Require(save.concertRound == 1 && save.animalRound == 2 && save.ocean.checkpoint.x == 1, "Cross-region progress overwritten.");
            save.completed.Remove("ocean-5"); save.Normalize(); Require(!save.KingdomComplete && save.stars == 63, "Ending allowed with missing region.");
        }
    }
}
