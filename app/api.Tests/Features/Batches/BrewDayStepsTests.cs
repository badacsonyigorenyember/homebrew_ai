using DotNet.Testcontainers.Builders;

using HomebrewApp.Features.Batches;

namespace HomebrewApp.Tests.Features.Batches;

public class BrewDayStepsTests
{
    private static readonly string s_process = File.ReadAllText(Path.Combine(
        CommonDirectoryPath.GetProjectDirectory().DirectoryPath,
        "TestData/recipe-1155-process.json"));

    [Fact]
    public void Generate_Recipe1155_GivesTheStepsInOrder()
    {
        var steps = BrewDaySteps.Generate(BrewProcess.Read(s_process), 1.0402m);

        (string Title, string Source)[] expected =
        [
            ("Strike water salts", "water.salts"),
            ("Sparge water salts", "water.salts"),
            ("Heat strike water", "mash.volumes.strike_l"),
            ("Mash in", "mash.volumes.grist_kg"),
            ("saccharification rest", "mash.steps[0]"),
            ("mash-out", "mash.steps[1]"),
            ("Sparge", "mash.volumes.sparge_l"),
            ("Pre-boil volume", "mash.volumes.preboil_l"),
            ("Boil", "boil.boil_min"),
            ("Add Columbus", "boil.additions[0]"),
            ("Whirlpool Citra", "boil.whirlpool[0]"),
            ("Chill", "chill"),
            ("Measure OG", "og"),
            ("Pitch SafAle US-05", "fermentation.pitch[0]")
        ];

        Assert.Equal(expected, steps.Select(s => (s.Title, s.Source)));
    }
}
