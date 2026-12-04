using System;
using System.IO;
using System.Runtime.Serialization.Json;
using WonderSound.Core;
using WonderSound.Tests;

public static class CoreTestRunner
{
    public sealed class ContentFile { public ForestLevelData[] forestLevels; }
    public static int Main(string[] args)
    {
        int passed = 0, failed = 0;
        foreach (var test in CoreScenarios.All())
        {
            try { test.Value(); Console.WriteLine("PASS " + test.Key); passed++; }
            catch (Exception error) { Console.WriteLine("FAIL " + test.Key + ": " + error.Message); failed++; }
        }
        try
        {
            using (var stream = File.OpenRead(args[0]))
            {
                var content = (ContentFile)new DataContractJsonSerializer(typeof(ContentFile)).ReadObject(stream);
                foreach (var level in content.forestLevels)
                {
                    level.Validate();
                    for (int y = 0; y < level.height; y++) for (int x = 0; x < level.width; x++)
                    {
                        var point = new GridPoint(x, y);
                        if (level.IsWalkable(point)) CoreScenarios.Require(PathFinder.Find(level, point, level.treasure) != null, "Stranded tile.");
                    }
                    var game = new ForestSession(level); game.Start();
                    foreach (var point in PathFinder.Find(level, game.Position, level.treasure)) game.Move(new GridPoint(point.x - game.Position.x, point.y - game.Position.y));
                    CoreScenarios.Require(game.ClaimReward(), "Configured level cannot finish.");
                    Console.WriteLine("PASS configured level " + level.id + " (all walkable tiles + full completion)"); passed++;
                }
            }
        }
        catch (Exception error) { Console.WriteLine("FAIL configured content: " + error); failed++; }
        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
