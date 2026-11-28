namespace HomebrewApp.Features.Batches;

public record PlannedValue(string Key, string Label, decimal Value, string Unit);

public record BrewDayStep(string Title, List<PlannedValue> PlannedValues, string Source);

public static class BrewDaySteps
{
    public static List<BrewDayStep> Generate(BrewProcess process, decimal og)
    {
        List<BrewDayStep> steps = [];

        if (process.Water.Salts.Count > 0)
        {
            steps.Add(new BrewDayStep(
                "Strike water salts",
                [.. process.Water.Salts.Select(s => new PlannedValue(s.Name, s.Name, s.StrikeG, "g"))],
                "water.salts"));
            steps.Add(new BrewDayStep(
                "Sparge water salts",
                [.. process.Water.Salts.Select(s => new PlannedValue(s.Name, s.Name, s.SpargeG, "g"))],
                "water.salts"));
        }

        steps.Add(new BrewDayStep(
            "Heat strike water",
            [
                new PlannedValue("strike_l", "Strike water", process.Mash.Volumes.StrikeL, "L"),
                new PlannedValue("strike_c", "Temperature", process.Mash.StrikeC, "°C")
            ],
            "mash.volumes.strike_l"));
        steps.Add(new BrewDayStep(
            "Mash in",
            [new PlannedValue("grist_kg", "Grist", process.Mash.Volumes.GristKg, "kg")],
            "mash.volumes.grist_kg"));

        foreach ((int index, MashStep mashStep) in process.Mash.Steps.Index())
        {
            steps.Add(new BrewDayStep(
                mashStep.Name,
                [
                    new PlannedValue("temp_c", "Temperature", mashStep.TempC, "°C"),
                    new PlannedValue("minutes", "Time", mashStep.Minutes, "min")
                ],
                $"mash.steps[{index}]"));
        }

        foreach ((int index, MashAddition addition) in process.Mash.Additions.Index())
        {
            steps.Add(new BrewDayStep(
                $"Add {addition.Name} to the mash",
                [
                    new PlannedValue("g", "Amount", addition.G, "g"),
                ],
                $"mash.additions[{index}]"));
        }

        steps.Add(new BrewDayStep(
            "Sparge",
            [new PlannedValue("sparge_l", "Sparge water", process.Mash.Volumes.SpargeL, "L")],
            "mash.volumes.sparge_l"));
        steps.Add(new BrewDayStep(
            "Pre-boil volume",
            [new PlannedValue("preboil_l", "Pre-boil volume", process.Mash.Volumes.PreboilL, "L")],
            "mash.volumes.preboil_l"));
        steps.Add(new BrewDayStep(
            "Boil",
            [new PlannedValue("boil_min", "Boil time", process.Boil.BoilMin, "min")],
            "boil.boil_min"));

        foreach ((int index, BoilAddition addition) in process.Boil.Additions.Index()
                     .OrderByDescending(a => a.Item.AtMin))
        {
            steps.Add(new BrewDayStep(
                $"Add {addition.Name}",
                [
                    new PlannedValue("g", "Amount", addition.G, "g"),
                    new PlannedValue("at_min", "At", addition.AtMin, "min")
                ],
                $"boil.additions[{index}]"));
        }

        foreach ((int index, WhirlpoolAddition addition) in process.Boil.Whirlpool.Index())
        {
            steps.Add(new BrewDayStep(
                $"Whirlpool {addition.Name}",
                [new PlannedValue("g", "Amount", addition.G, "g")],
                $"boil.whirlpool[{index}]"));
        }

        steps.Add(new BrewDayStep("Chill", [], "chill"));
        steps.Add(new BrewDayStep("Measure OG", [new PlannedValue("og", "OG", og, "SG")], "og"));

        foreach ((int index, PitchedYeast pitchedYeast) in process.Fermentation.Pitch.Index())
        {
            steps.Add(new BrewDayStep(
                $"Pitch {pitchedYeast.Name}",
                [new PlannedValue("amount", "Amount", pitchedYeast.Amount, pitchedYeast.Unit)],
                $"fermentation.pitch[{index}]"));
        }



        return steps;
    }
}
