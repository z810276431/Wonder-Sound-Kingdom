using System;
using System.Collections.Generic;
using System.IO;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public static class CoreScenarios
    {
        public static Dictionary<string, Action> All()
        {
            return new Dictionary<string, Action> {
                { "BFS routes around a wall instead of pointing through it", RoutesAroundWall },
                { "BFS reports unreachable and already-arrived distinctly", UnreachableAndArrived },
                { "Invalid and impossible maps are rejected", InvalidMaps },
                { "Movement respects walls, edges and single-axis steps", DiscreteMovement },
                { "Listening and paused states suppress movement", StateGuards },
                { "Treasure can only be claimed once per session", RewardState },
                { "Saved positions restore safely", Restore },
                { "Rewards are idempotent across repeated completions", RewardLedger },
                { "Corrupt progress fields normalize safely", NormalizeProgress },
                { "Audio settings clamp invalid and silent-voice values", Settings },
                { "Animal quiz allows retries without losing progress", AnimalQuiz },
                { "Music waits for playback and accepts untimed sequences", Music },
                { "Music mistakes restart only the current melody", MusicRetry },
                { "Music configuration is copied and validated", MusicConfiguration },
                { "All eight notes can complete a scale", EightNotes },
                { "Release versions compare numerically and reject malformed tags", ReleaseVersions },
                { "Update links remain on configured release repositories", ReleaseLinks },
                { "Voice preferences reject unknown providers safely", VoicePreferences },
                { "Missing saves use defaults", MissingSave },
                { "Atomic saves retain the previous valid version", AtomicBackup },
                { "Corrupt primary recovers without destroying backup", CorruptPrimary },
                { "Both corrupt save files fall back safely", BothCorrupt }
            };
        }
        public static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        private static ForestLevelData Map()
        {
            return new ForestLevelData { id = "test", width = 5, height = 5, start = new GridPoint(0, 2), treasure = new GridPoint(4, 2), obstacles = new[] { new GridPoint(2, 1), new GridPoint(2, 2), new GridPoint(2, 3) } };
        }
        private static void RoutesAroundWall()
        {
            var map = Map(); var path = PathFinder.Find(map, map.start, map.treasure);
            Require(path != null && path.Count == 8, "Expected an eight-step detour.");
            GridPoint previous = map.start;
            foreach (GridPoint point in path)
            {
                Require(map.IsWalkable(point), "Path crossed an obstacle.");
                Require(Math.Abs(point.x - previous.x) + Math.Abs(point.y - previous.y) == 1, "Non-adjacent path step."); previous = point;
            }
            Require(previous == map.treasure, "Path missed target.");
            var fromWall = new GridPoint(1, 2);
            var detour = PathFinder.Find(map, fromWall, map.treasure);
            Require(PathFinder.DirectionKey(fromWall, detour[0]) == "up", "Hint must route around the wall.");
        }
        private static void UnreachableAndArrived()
        {
            var map = Map(); map.obstacles = new[] { new GridPoint(2, 0), new GridPoint(2, 1), new GridPoint(2, 2), new GridPoint(2, 3), new GridPoint(2, 4) };
            Require(PathFinder.Find(map, map.start, map.treasure) == null, "Sealed wall should be unreachable.");
            Require(PathFinder.Find(map, map.start, map.start).Count == 0, "Already arrived should have zero steps.");
            Require(PathFinder.Find(map, new GridPoint(-1, 0), map.start) == null, "Out-of-bounds origin accepted.");
        }
        private static void InvalidMaps()
        {
            var map = Map(); map.treasure = new GridPoint(2, 2);
            bool failed = false; try { map.Validate(); } catch (ArgumentException) { failed = true; }
            Require(failed, "Blocked treasure accepted.");
            map = Map(); map.start = map.treasure; failed = false;
            try { map.Validate(); } catch (ArgumentException) { failed = true; }
            Require(failed, "Zero-effort reward map accepted.");
        }
        private static void DiscreteMovement()
        {
            var session = new ForestSession(Map()); session.Start();
            Require(session.Move(new GridPoint(1, 1)) == MoveResult.Ignored, "Diagonal accepted.");
            Require(session.Move(new GridPoint(0, 0)) == MoveResult.Ignored, "Zero direction accepted.");
            Require(session.Move(PathFinder.Left) == MoveResult.Blocked, "Boundary crossed.");
            Require(session.Move(PathFinder.Right) == MoveResult.Moved, "Walkable tile rejected.");
            Require(session.Move(PathFinder.Right) == MoveResult.Blocked && session.Moves == 1, "Obstacle crossed or move count wrong.");
        }
        private static void StateGuards()
        {
            var session = new ForestSession(Map());
            Require(session.Move(PathFinder.Up) == MoveResult.Ignored, "Moved before ready.");
            session.BeginTutorial(); session.Start();
            Require(session.Listen().Count == 8 && session.State == ForestState.Listening, "Listen did not enter state.");
            Require(session.Move(PathFinder.Up) == MoveResult.Ignored, "Moved during hint.");
            session.Pause(); session.EndListening();
            Require(session.State == ForestState.Paused, "Late speech callback resumed paused game.");
            Require(session.Move(PathFinder.Up) == MoveResult.Ignored, "Moved while paused.");
            session.Resume(); Require(session.Move(PathFinder.Up) == MoveResult.Moved, "Could not resume.");
        }
        private static void RewardState()
        {
            var session = new ForestSession(Map()); session.Start();
            Require(!session.ClaimReward(), "Reward available before goal.");
            foreach (var point in PathFinder.Find(session.Level, session.Position, session.Level.treasure))
                session.Move(new GridPoint(point.x - session.Position.x, point.y - session.Position.y));
            Require(session.State == ForestState.TreasureFound, "Goal state missing.");
            Require(session.ClaimReward() && !session.ClaimReward(), "Double session reward.");
            session.Finish(); Require(session.State == ForestState.Finished, "Session did not finish.");
        }
        private static void Restore()
        {
            var session = new ForestSession(Map());
            Require(!session.Restore(new GridPoint(2, 2), 100), "Restored into a wall.");
            Require(!session.Restore(session.Level.treasure, 100), "Restored onto already-found treasure.");
            Require(session.Restore(new GridPoint(1, 4), 13) && session.Moves == 13, "Valid restore failed.");
            Require(session.Position == new GridPoint(1, 4) && session.State == ForestState.Playing, "Wrong restored state.");
            Require(!session.Restore(new GridPoint(0, 0), 0), "Mid-session restore accepted.");
        }
        private static void RewardLedger()
        {
            var save = new PlayerSaveData();
            Require(save.Award("forest-1") && !save.Award("forest-1") && save.stars == 3, "Reward duplicated.");
            save.Award("animal"); save.Award("concert"); save.Normalize();
            Require(save.stars == 9 && save.completed.Count == 3, "Reward tally wrong.");
        }
        private static void NormalizeProgress()
        {
            var save = new PlayerSaveData { stars = 9999, selectedPet = "owl", activeLevel = 99, activeGame = "unknown", completed = new List<string> { "forest-1", "forest-1", "fake" } };
            save.Normalize();
            Require(save.stars == 3 && save.completed.Count == 1 && save.selectedPet == "rabbit" && save.activeGame == "" && save.activeLevel == 4, "Invalid progress survived normalization.");
        }
        private static void Settings()
        {
            var settings = new AccessibilitySettings { voiceVolume = 0, effectsVolume = float.NaN, musicVolume = 7, voiceSpeed = -1, soundMode = (SoundMode)42 };
            settings.Normalize();
            Require(settings.voiceVolume == .2f && settings.effectsVolume == .8f && settings.musicVolume == 1 && settings.voiceSpeed == .75f && settings.soundMode == SoundMode.Speakers, "Settings not safely clamped.");
        }
        private static void AnimalQuiz()
        {
            var quiz = new AnimalSession(new[] { "bird", "frog", "owl" }, 0);
            Require(!quiz.Choose("frog") && quiz.Round == 0, "Wrong answer advanced round.");
            Require(quiz.Choose("bird") && quiz.Choose("frog") && quiz.Choose("owl"), "Correct answers rejected.");
            Require(quiz.Finished && !quiz.Choose("owl"), "Quiz awarded after completion.");
        }
        private static void Music()
        {
            var music = new MusicSession(new[] { new[] { 0, 1 }, new[] { 2, 3 } }, 0);
            Require(music.Play(0) == NoteResult.Ignored, "Notes accepted during playback."); music.EndListening();
            Require(music.Play(0) == NoteResult.Correct && music.Play(1) == NoteResult.RoundComplete, "First melody failed.");
            Require(music.Listening && music.Round == 1, "Next melody was not queued."); music.EndListening();
            Require(music.Play(2) == NoteResult.Correct && music.Play(3) == NoteResult.Finished, "Final melody failed.");
            Require(music.Play(0) == NoteResult.Ignored, "Completed music still accepted input.");
        }
        private static void MusicRetry()
        {
            var music = new MusicSession(new[] { new[] { 0, 1 } }, 0); music.EndListening(); music.Play(0);
            Require(music.Play(3) == NoteResult.TryAgain && music.Round == 0 && music.NoteIndex == 0, "Mistake did not restart current melody.");
            music.Play(0); music.BeginListening();
            Require(music.NoteIndex == 0 && music.Play(1) == NoteResult.Ignored, "Replay retained partial input.");
        }
        private static void MusicConfiguration()
        {
            int[] original = { 0 }; var music = new MusicSession(new[] { original }, 0); original[0] = 3;
            int[] exposed = music.Sequence; exposed[0] = 2; music.EndListening();
            Require(music.Play(0) == NoteResult.Finished, "External mutation changed melody.");
            bool failed = false; try { new MusicSession(new[] { new[] { 8 } }, 0); } catch (ArgumentException) { failed = true; }
            Require(failed, "Unknown note accepted.");
        }
        private static void EightNotes()
        {
            var music = new MusicSession(new[] { new[] { 0, 1, 2, 3, 4, 5, 6, 7 } }, 0); music.EndListening();
            Require(music.Play(8) == NoteResult.Ignored && music.Play(-1) == NoteResult.Ignored, "Out-of-range note accepted.");
            for (int i = 0; i < 7; i++) Require(music.Play(i) == NoteResult.Correct, "Valid scale note rejected: " + i);
            Require(music.Play(7) == NoteResult.Finished, "High C did not finish the scale.");
        }
        private static void ReleaseVersions()
        {
            Require(UpdatePolicy.IsNewer("0.2.0", "v0.10.0"), "Versions compared lexically.");
            Require(!UpdatePolicy.IsNewer("0.2.0", "v0.2.0") && !UpdatePolicy.IsNewer("0.2.0", "0.1.9"), "Same or older version offered as update.");
            Version parsed;
            foreach (string value in new[] { "v0.3.0-beta", "latest", "0.2", "1.2.3.4", "1.2.3\n", "-1.0.0", "999999999999.0.0" })
                Require(!UpdatePolicy.TryVersion(value, out parsed), "Invalid stable release tag accepted: " + value);
        }
        private static void ReleaseLinks()
        {
            Require(UpdatePolicy.LatestManifest == "https://gitee.com/" + UpdatePolicy.GiteeRepository + "/raw/main/Updates/latest.json", "Gitee update manifest escaped the public raw branch.");
            Require(UpdatePolicy.IsOfficialReleaseUrl(UpdatePolicy.ReleasesPage + "/tag/v0.2.0"), "Official release rejected.");
            Require(UpdatePolicy.IsOfficialReleaseUrl("https://github.com/" + UpdatePolicy.Repository + "/releases/tag/v0.4.2"), "Legacy GitHub release page rejected.");
            foreach (string url in new[] { "http://gitee.com/" + UpdatePolicy.GiteeRepository + "/releases", "https://gitee.com.evil.example/" + UpdatePolicy.GiteeRepository + "/releases", "https://gitee.com/another/repository/releases", "file:///C:/game.exe", "https://gitee.com/" + UpdatePolicy.GiteeRepository + "/releases-evil", "https://user@gitee.com/" + UpdatePolicy.GiteeRepository + "/releases", "http://github.com/" + UpdatePolicy.Repository + "/releases", "https://github.com.evil.example/" + UpdatePolicy.Repository + "/releases", "https://github.com/another/repository/releases", "https://github.com/" + UpdatePolicy.Repository + "/releases-evil", "https://user@github.com/" + UpdatePolicy.Repository + "/releases" })
                Require(!UpdatePolicy.IsOfficialReleaseUrl(url), "Untrusted update URL accepted: " + url);
        }
        private static void VoicePreferences()
        {
            var settings = new AccessibilitySettings { voiceId = "not-a-voice" }; settings.Normalize();
            Require(settings.voiceId == "xiaoxiao", "Invalid voice did not fall back.");
            foreach (string id in new[] { "xiaoxiao", "xiaoyi", "yunxi", "huihui", "doubao" })
            { settings.voiceId = id; settings.Normalize(); Require(settings.voiceId == id, "Supported voice lost."); }
        }
        public sealed class NumberSave { public int value; }
        private static AtomicStore<NumberSave> Store(string path)
        { return new AtomicStore<NumberSave>(path, value => value.value.ToString(), text => new NumberSave { value = int.Parse(text) }, value => { if (value.value < 0) throw new FormatException(); }); }
        private static void Temporary(Action<string> action)
        {
            string directory = Path.Combine(Path.GetTempPath(), "wonder-sound-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
            try { action(Path.Combine(directory, "save.json")); }
            finally
            {
                string resolved = Path.GetFullPath(directory);
                string expected = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "wonder-sound-tests-";
                if (!resolved.StartsWith(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe test cleanup path.");
                Directory.Delete(resolved, true);
            }
        }
        private static void MissingSave() { Temporary(path => Require(Store(path).Load().value == 0, "Missing save did not default.")); }
        private static void AtomicBackup()
        {
            Temporary(path => { var store = Store(path); store.Save(new NumberSave { value = 3 }); store.Save(new NumberSave { value = 6 }); Require(store.Load().value == 6 && File.ReadAllText(path + ".bak") == "3" && !File.Exists(path + ".tmp"), "Atomic replacement or backup failed."); });
        }
        private static void CorruptPrimary()
        {
            Temporary(path => {
                var store = Store(path); store.Save(new NumberSave { value = 3 }); store.Save(new NumberSave { value = 6 });
                File.WriteAllText(path, "partial write");
                Require(store.Load().value == 3 && store.Recovered, "Backup not recovered.");
                store.Save(new NumberSave { value = 9 });
                Require(store.Load().value == 9 && File.ReadAllText(path + ".bak") == "3", "Corrupt primary overwrote healthy backup.");
            });
        }
        private static void BothCorrupt()
        {
            Temporary(path => { File.WriteAllText(path, "bad"); File.WriteAllText(path + ".bak", "bad"); var store = Store(path); Require(store.Load().value == 0 && store.Recovered, "Corrupt pair did not recover safely."); });
        }
    }
}
