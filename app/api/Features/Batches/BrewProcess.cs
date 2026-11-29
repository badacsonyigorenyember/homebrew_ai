using System.Text.Json;

namespace HomebrewApp.Features.Batches;

public record ProcessSalt(string Name, decimal StrikeG, decimal SpargeG);

public record ProcessWater(List<ProcessSalt> Salts);

public record MashVolumes(decimal StrikeL, decimal GristKg, decimal SpargeL, decimal PreboilL);

public record MashStep(string Name, decimal TempC, decimal Minutes);

public record MashAddition(string Name, decimal G);

public record ProcessMash(MashVolumes Volumes, decimal StrikeC, List<MashStep> Steps, List<MashAddition> Additions);

public record BoilAddition(string Name, decimal G, decimal AtMin);

public record WhirlpoolAddition(string Name, decimal G);

public record ProcessBoil(decimal BoilMin, List<BoilAddition> Additions, List<WhirlpoolAddition> Whirlpool);

public record PitchedYeast(string Name, decimal Amount, string Unit);

public record ProcessFermentation(List<PitchedYeast> Pitch);

public record BrewProcess(ProcessWater Water, ProcessMash Mash, ProcessBoil Boil, ProcessFermentation Fermentation)
{
    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    public static BrewProcess Read(string process)
        => JsonSerializer.Deserialize<BrewProcess>(process, s_options)
           ?? throw new JsonException("The process is null.");
}
