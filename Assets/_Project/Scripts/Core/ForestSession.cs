using System;
using System.Collections.Generic;

namespace WonderSound.Core
{
    public enum ForestState { Welcome, Tutorial, Playing, Listening, TreasureFound, Reward, Finished, Paused }
    public enum MoveResult { Ignored, Blocked, Moved, TreasureFound }

    public sealed class ForestSession
    {
        public ForestLevelData Level { get; private set; }
        public GridPoint Position { get; private set; }
        public ForestState State { get; private set; }
        public int Moves { get; private set; }
        public ForestSession(ForestLevelData level)
        {
            if (level == null) throw new ArgumentNullException("level");
            level.Validate();
            Level = level;
            Position = level.start;
            State = ForestState.Welcome;
        }
        public void BeginTutorial() { if (State == ForestState.Welcome) State = ForestState.Tutorial; }
        public void Start() { if (State == ForestState.Welcome || State == ForestState.Tutorial) State = ForestState.Playing; }
        public bool Restore(GridPoint point, int moves)
        {
            if (State != ForestState.Welcome || point == Level.treasure || !Level.IsWalkable(point) ||
                PathFinder.Find(Level, point, Level.treasure) == null) return false;
            Position = point;
            Moves = Math.Max(0, moves);
            State = ForestState.Playing;
            return true;
        }
        public MoveResult Move(GridPoint direction)
        {
            if (State != ForestState.Playing || Math.Abs(direction.x) + Math.Abs(direction.y) != 1) return MoveResult.Ignored;
            GridPoint next = Position + direction;
            if (!Level.IsWalkable(next)) return MoveResult.Blocked;
            Position = next;
            Moves++;
            if (Position == Level.treasure) { State = ForestState.TreasureFound; return MoveResult.TreasureFound; }
            return MoveResult.Moved;
        }
        public List<GridPoint> Listen()
        {
            if (State != ForestState.Playing) return null;
            State = ForestState.Listening;
            return PathFinder.Find(Level, Position, Level.treasure);
        }
        public void EndListening() { if (State == ForestState.Listening) State = ForestState.Playing; }
        public void Pause() { if (State == ForestState.Playing || State == ForestState.Listening) State = ForestState.Paused; }
        public void Resume() { if (State == ForestState.Paused) State = ForestState.Playing; }
        public bool ClaimReward()
        {
            if (State != ForestState.TreasureFound) return false;
            State = ForestState.Reward;
            return true;
        }
        public void Finish() { if (State == ForestState.Reward) State = ForestState.Finished; }
    }
}
