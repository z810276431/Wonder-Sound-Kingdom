using System;
using System.Collections.Generic;

namespace WonderSound.Core
{
    [Serializable]
    public struct GridPoint : IEquatable<GridPoint>
    {
        public int x;
        public int y;
        public GridPoint(int x, int y) { this.x = x; this.y = y; }
        public bool Equals(GridPoint other) { return x == other.x && y == other.y; }
        public override bool Equals(object obj) { return obj is GridPoint && Equals((GridPoint)obj); }
        public override int GetHashCode() { return (x * 397) ^ y; }
        public static GridPoint operator +(GridPoint a, GridPoint b) { return new GridPoint(a.x + b.x, a.y + b.y); }
        public static bool operator ==(GridPoint a, GridPoint b) { return a.Equals(b); }
        public static bool operator !=(GridPoint a, GridPoint b) { return !a.Equals(b); }
    }

    [Serializable]
    public sealed class ForestLevelData
    {
        public string id;
        public string title;
        public int width;
        public int height;
        public GridPoint start;
        public GridPoint treasure;
        public GridPoint[] obstacles = new GridPoint[0];
        public bool IsInside(GridPoint point) { return point.x >= 0 && point.y >= 0 && point.x < width && point.y < height; }
        public bool IsWalkable(GridPoint point)
        {
            if (!IsInside(point)) return false;
            if (obstacles != null)
                for (int i = 0; i < obstacles.Length; i++) if (obstacles[i] == point) return false;
            return true;
        }
        public void Validate()
        {
            if (width < 2 || height < 2 || width > 20 || height > 20 || string.IsNullOrEmpty(id))
                throw new ArgumentException("Invalid level dimensions or ID.");
            if (!IsWalkable(start) || !IsWalkable(treasure) || start == treasure || PathFinder.Find(this, start, treasure) == null)
                throw new ArgumentException("A level must have a reachable treasure, distinct from its start.");
            if (obstacles != null)
                foreach (GridPoint obstacle in obstacles)
                    if (!IsInside(obstacle)) throw new ArgumentException("Obstacle is outside the map.");
        }
    }

    public static class PathFinder
    {
        public static readonly GridPoint Up = new GridPoint(0, 1);
        public static readonly GridPoint Down = new GridPoint(0, -1);
        public static readonly GridPoint Left = new GridPoint(-1, 0);
        public static readonly GridPoint Right = new GridPoint(1, 0);
        private static readonly GridPoint[] Directions = { Up, Down, Left, Right };
        // Null means unreachable; an empty list means already at the destination.
        public static List<GridPoint> Find(ForestLevelData map, GridPoint start, GridPoint target)
        {
            if (map == null || !map.IsWalkable(start) || !map.IsWalkable(target)) return null;
            var frontier = new Queue<GridPoint>();
            var previous = new Dictionary<GridPoint, GridPoint>();
            frontier.Enqueue(start);
            previous.Add(start, start);
            while (frontier.Count > 0)
            {
                GridPoint current = frontier.Dequeue();
                if (current == target)
                {
                    var path = new List<GridPoint>();
                    while (current != start) { path.Add(current); current = previous[current]; }
                    path.Reverse();
                    return path;
                }
                foreach (GridPoint direction in Directions)
                {
                    GridPoint next = current + direction;
                    if (!map.IsWalkable(next) || previous.ContainsKey(next)) continue;
                    previous.Add(next, current);
                    frontier.Enqueue(next);
                }
            }
            return null;
        }
        public static string DirectionKey(GridPoint from, GridPoint to)
        {
            if (to.x < from.x) return "left";
            if (to.x > from.x) return "right";
            return to.y > from.y ? "up" : "down";
        }
    }
}
