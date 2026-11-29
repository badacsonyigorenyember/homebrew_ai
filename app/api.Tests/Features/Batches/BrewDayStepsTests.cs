using System.Text.Json;
using System.Text.Json.Nodes;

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

    [Fact]
    public void Generate_Recipe1155_CopiesThePlannedValues()
    {
        var steps = BrewDaySteps.Generate(BrewProcess.Read(s_process), 1.0402m);

        (string Title, string Key, decimal Value, string Unit)[] expected =
        [
            ("Strike water salts", "gypsum", 7.2m, "g"),
            ("Strike water salts", "calcium chloride", 0.3m, "g"),
            ("Sparge water salts", "gypsum", 12.1m, "g"),
            ("Sparge water salts", "calcium chloride", 0.5m, "g"),
            ("Heat strike water", "strike_l", 11.1m, "L"),
            ("Heat strike water", "strike_c", 72.7m, "°C"),
            ("Mash in", "grist_kg", 3.7m, "kg"),
            ("saccharification rest", "temp_c", 66.5m, "°C"),
            ("saccharification rest", "minutes", 60m, "min"),
            ("mash-out", "temp_c", 77m, "°C"),
            ("mash-out", "minutes", 10m, "min"),
            ("Sparge", "sparge_l", 18.6m, "L"),
            ("Pre-boil volume", "preboil_l", 26m, "L"),
            ("Boil", "boil_min", 60m, "min"),
            ("Add Columbus", "g", 18m, "g"),
            ("Add Columbus", "at_min", 60m, "min"),
            ("Whirlpool Citra", "g", 13m, "g"),
            ("Measure OG", "og", 1.0402m, "SG"),
            ("Pitch SafAle US-05", "amount", 16m, "g"),
        ];

        Assert.Equal(expected,
            steps.SelectMany(s => s.PlannedValues.Select(pv => (s.Title, pv.Key, pv.Value, pv.Unit))));
    }

    [Fact]
    public void Generate_EmptyLists_GiveNoSteps()
    {
        var process = BrewProcess.Read(s_process);
        var empty = process with
        {
            Water = new ProcessWater([]),
            Boil = process.Boil with { Additions = [], Whirlpool = [] },
            Fermentation = new ProcessFermentation([])
        };

        var steps = BrewDaySteps.Generate(empty, 1.0402m);

        string[] expected =
        [
            "Heat strike water", "Mash in", "saccharification rest", "mash-out", "Sparge", "Pre-boil volume", "Boil",
            "Chill", "Measure OG"
        ];
        Assert.Equal(expected, steps.Select(s => s.Title));
    }

    [Fact]
    public void Generate_BoilAdditions_LongestFirstWithTheirOwnIndex()
    {
        var process = BrewProcess.Read(s_process);
        var twoHops = process with
        {
            Boil = process.Boil with
            {
                Additions = [new BoilAddition("Cascade", 10m, 15m), new BoilAddition("Columbus", 18m, 60m)]
            }
        };

        var steps = BrewDaySteps.Generate(twoHops, 1.0402m);

        (string Title, string source)[] expected =
        [
            ("Add Columbus", "boil.additions[1]"),
            ("Add Cascade", "boil.additions[0]")
        ];
        Assert.Equal(expected, steps
            .Where(s => s.Source.StartsWith("boil.additions"))
            .Select(s => (s.Title, s.Source))
        );
    }

    [Fact]
    public void Read_WithoutStrikeL_ThrowsNamingTheKeyAndItsPlace()
    {
        var node = JsonNode.Parse(s_process)!;
        node["mash"]!["volumes"]!.AsObject().Remove("strike_l");

        var exception = Assert.Throws<JsonException>(() => BrewProcess.Read(node.ToJsonString()));

        Assert.Equal("$.mash.volumes", exception.Path);
        Assert.Contains("'strike_l'", exception.Message);
    }
}
