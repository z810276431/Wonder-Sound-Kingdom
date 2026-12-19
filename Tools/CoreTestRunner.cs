using System;
using System.IO;
using System.Runtime.Serialization.Json;
using WonderSound.Core;
using WonderSound.Tests;

public static class CoreTestRunner
{
    public sealed class ContentFile { public ForestLevelData[] forestLevels; public RegionDefinition[] regions; public LearningLesson[] lessons; public LearningWord[] lexicon; public StoryWorkshopDefinition storyWorkshop; }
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
                LearningScenarios.CompleteAll(content.lessons, content.lexicon); passed++; Console.WriteLine("PASS 15 advanced lessons / 270 variants complete and restore");
                LearningScenarios.PinyinAndEditing(content.lessons, content.lexicon); passed++; Console.WriteLine("PASS pinyin tones, Chinese candidate editing and pause guards");
                LearningScenarios.WholeWordSpelling(content.lessons, content.lexicon); passed++; Console.WriteLine("PASS whole-word pinyin, syllable input, errors and draft recovery");
                LearningScenarios.SavesRecordsAndRewards(content.lessons, content.lexicon); passed++; Console.WriteLine("PASS learning records, content migration, isolated drafts and 111 stars");
                StoryWorkshopScenarios.Combinations(content.storyWorkshop); passed++; Console.WriteLine("PASS story workshop validates 27 accessible card combinations");
                foreach (var region in content.regions)
                {
                    region.Validate();
                    foreach (var level in region.levels) { RegionScenarios.Complete(level); Console.WriteLine("PASS new region full completion and recovery " + level.id); passed++; }
                }
                RegionScenarios.InterruptedAndCorruptStates(content.regions); passed++; Console.WriteLine("PASS all region pause guards and corrupt recovery");
                RegionScenarios.RewardAndRegionIsolation(content.regions); passed++; Console.WriteLine("PASS 66 stars, five-region ending and independent progress");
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
