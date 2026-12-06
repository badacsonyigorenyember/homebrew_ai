using System.ComponentModel.DataAnnotations;
using System.Text.Json;

using HomebrewApp.Data;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HomebrewApp.Features.Batches;

public record BatchSummaryResponse(
    long Id,
    int Number,
    string Name,
    string StyleCode,
    string? StyleName,
    DateOnly BrewDate,
    string Status);

public record CreateBatchRequest(
    [Required] long? RecipeId,
    [Required] string? Name,
    [Required] DateOnly? BrewDate);

public record BatchResponse(
    long Id,
    int Number,
    string Name,
    long RecipeId,
    DateOnly BrewDate,
    string Status,
    decimal BatchL,
    decimal EfficiencyPct,
    decimal? OG,
    decimal? FG,
    decimal? ABV,
    decimal? IBU,
    decimal? SRM,
    List<BatchItemResponse> Items);

public record BatchItemResponse(
    long Id,
    long? SourceItemId,
    long? IngredientId,
    string RawName,
    string Usage,
    decimal? TimeMin,
    decimal? Percentage,
    decimal Amount,
    string Unit);

public record BatchStepResponse(
    long Id,
    int Position,
    string Title,
    List<PlannedValue> Planned,
    Dictionary<string, decimal> Actual,
    string? Note,
    DateTime? DoneAt);

public record BatchItemGroups(
    List<BatchItemResponse> Fermentables,
    List<BatchItemResponse> Hops,
    List<BatchItemResponse> Yeast,
    List<BatchItemResponse> Extras);

public record BatchDetailResponse(
    long Id,
    int Number,
    string Name,
    string StyleCode,
    string? StyleName,
    DateOnly BrewDate,
    string Status,
    decimal? OG,
    decimal? MeasuredOG,
    decimal? FG,
    decimal? ABV,
    decimal? IBU,
    decimal? SRM,
    BatchItemGroups Items,
    List<BatchStepResponse> Steps);

public record UpdateStepRequest(
    bool? Done = null,
    Dictionary<string, JsonElement>? Actual = null,
    string? Note = null);

public static class BatchEndpoints
{
    public static IEndpointRouteBuilder MapBatchEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/batches");

        group.MapGet("/", ListBatches);

        group.MapGet("/{id:long}", GetBatch)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateBatch)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:long}/steps/{stepId:long}", UpdateStep)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<Results<Created<BatchResponse>, ProblemHttpResult>> CreateBatch(
        CreateBatchRequest request,
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var recipe = await context.Recipes
            .Include(r => r.Items)
            .SingleOrDefaultAsync(r => r.Id == request.RecipeId, cancellationToken);

        if (recipe is null)
        {
            return TypedResults.Problem("There is no recipe with id: " + request.RecipeId,
                statusCode: StatusCodes.Status404NotFound);
        }

        if (recipe.Process is null)
        {
            return TypedResults.Problem("The recipe has no process and so cannot be brewed.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (recipe.OG is null)
        {
            return TypedResults.Problem("The recipe has no og.", statusCode: StatusCodes.Status400BadRequest);
        }

        BrewProcess process;

        try
        {
            process = BrewProcess.Read(recipe.Process);
        }
        catch (JsonException exception)
        {
            return TypedResults.Problem($"The recipe's process cannot be read at {exception.Path}, {exception.Message}",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var highestNumber = await context.Batches.MaxAsync(b => (int?)b.Number, cancellationToken);
        var brewDaySteps = BrewDaySteps.Generate(process, recipe.OG.Value);

        var batch = new Batch
        {
            Number = (highestNumber ?? 0) + 1,
            Name = request.Name!,
            BrewDate = request.BrewDate!.Value,
            RecipeId = recipe.Id,
            Status = "plan",
            BatchL = recipe.BatchL,
            EfficiencyPct = recipe.EfficiencyPct,
            Process = recipe.Process,
            OG = recipe.OG,
            FG = recipe.FG,
            ABV = recipe.ABV,
            IBU = recipe.IBU,
            SRM = recipe.SRM,
            Items =
            [
                .. recipe.Items.Select(i => new BatchItem
                {
                    SourceItemId = i.Id,
                    IngredientId = i.IngredientId,
                    RawName = i.RawName,
                    Usage = i.Usage,
                    TimeMin = i.TimeMin,
                    Percentage = i.Percentage,
                    Amount = i.Amount,
                    Unit = i.Unit,
                    Changed = false
                })
            ],
            Steps =
            [
                .. brewDaySteps.Select((step, position) => new BatchStep
                {
                    Phase = "brew_day",
                    Position = position,
                    Title = step.Title,
                    Source = step.Source,
                    Planned = JsonSerializer.Serialize(step.PlannedValues, JsonSerializerOptions.Web),
                    Actual = "{}",
                    StepDate = request.BrewDate,
                    DatePinned = false
                })
            ],
        };

        context.Batches.Add(batch);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var response = new BatchResponse(batch.Id, batch.Number, batch.Name, batch.RecipeId, batch.BrewDate,
            batch.Status, batch.BatchL, batch.EfficiencyPct, batch.OG, batch.FG, batch.ABV, batch.IBU, batch.SRM,
            [
                .. batch.Items.Select(i => new BatchItemResponse(i.Id, i.SourceItemId, i.IngredientId, i.RawName,
                    i.Usage, i.TimeMin, i.Percentage, i.Amount, i.Unit))
            ]);

        return TypedResults.Created($"/api/batches/{batch.Id}", response);
    }

    private static async Task<Ok<List<BatchSummaryResponse>>> ListBatches(
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        var batches = await context.Batches
            .OrderByDescending(b => b.BrewDate)
            .ThenByDescending(b => b.Number)
            .Select(b => new BatchSummaryResponse(b.Id, b.Number, b.Name, b.Recipe.Style.Code,
                b.Recipe.Style.Name, b.BrewDate, b.Status))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(batches);
    }

    private static async Task<Results<Ok<BatchDetailResponse>, ProblemHttpResult>> GetBatch(
        long id,
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        var batch = await context.Batches
            .Include(b => b.Recipe).ThenInclude(r => r.Style)
            .Include(b => b.Items).ThenInclude(i => i.Ingredient)
            .Include(b => b.Steps.Where(s => s.Phase == "brew_day").OrderBy(s => s.Position))
            .AsSplitQuery()
            .SingleOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (batch is null)
        {
            return TypedResults.Problem($"There is no batch with id: {id}",
                statusCode: StatusCodes.Status404NotFound);
        }

        var batchItemGroups = new BatchItemGroups(
            ItemsOfKind(batch.Items, "fermentable"),
            ItemsOfKind(batch.Items, "hop"),
            ItemsOfKind(batch.Items, "yeast"),
            [
                .. batch.Items.Where(i => i.Ingredient?.Kind is not ("fermentable" or "hop" or "yeast"))
                    .Select(ToItemResponse)
            ]);

        return TypedResults.Ok(new BatchDetailResponse(
            batch.Id,
            batch.Number,
            batch.Name,
            batch.Recipe.Style.Code,
            batch.Recipe.Style.Name,
            batch.BrewDate,
            batch.Status,
            batch.OG,
            MeasuredOG(batch.Steps),
            batch.FG,
            batch.ABV,
            batch.IBU,
            batch.SRM,
            batchItemGroups,
            [.. batch.Steps.Select(ToStepResponse)]));
    }

    private static BatchStepResponse ToStepResponse(BatchStep step) => new(
        step.Id,
        step.Position,
        step.Title,
        ReadPlanned(step),
        ReadActual(step),
        step.Note,
        step.DoneAt);

    private static List<PlannedValue> ReadPlanned(BatchStep step) =>
        JsonSerializer.Deserialize<List<PlannedValue>>(step.Planned, JsonSerializerOptions.Web) ?? [];

    private static Dictionary<string, decimal> ReadActual(BatchStep step) =>
        JsonSerializer.Deserialize<Dictionary<string, decimal>>(step.Actual, JsonSerializerOptions.Web) ??
        new Dictionary<string, decimal>();

    private static decimal? MeasuredOG(List<BatchStep> steps)
    {
        var ogStep = steps.SingleOrDefault(s => s.Source == "og");

        if (ogStep is null || !ReadActual(ogStep).TryGetValue("og", out var og))
        {
            return null;
        }

        return og;
    }

    private static BatchItemResponse ToItemResponse(BatchItem item) => new(
        item.Id,
        item.SourceItemId,
        item.IngredientId,
        item.RawName,
        item.Usage,
        item.TimeMin,
        item.Percentage,
        item.Amount,
        item.Unit);

    private static List<BatchItemResponse> ItemsOfKind(List<BatchItem> items, string kind) =>
        [.. items.Where(i => i.Ingredient?.Kind == kind).Select(ToItemResponse)];

    private static async Task<Results<Ok<BatchStepResponse>, ValidationProblem, ProblemHttpResult>> UpdateStep(long id,
        long stepId, UpdateStepRequest request, AppDbContext context, TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var step = await context.BatchSteps
            .AsTracking()
            .SingleOrDefaultAsync(b => b.Id == stepId && b.BatchId == id, cancellationToken);

        if (step is null)
        {
            return TypedResults.Problem($"Batch {id} has no step with id: {stepId}",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (request.Done is not null)
        {
            step.DoneAt = request.Done.Value ? timeProvider.GetUtcNow().UtcDateTime : null;
        }

        if (request.Actual is not null)
        {
            var errors = ActualErrors(request.Actual, ReadPlanned(step));

            if (errors.Count > 0)
            {
                return TypedResults.ValidationProblem(errors);
            }

            var actual = request.Actual.ToDictionary(a => a.Key, a => a.Value.GetDecimal());

            step.Actual = JsonSerializer.Serialize(actual, JsonSerializerOptions.Web);
        }

        if (request.Note is not null)
        {
            step.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        }

        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(ToStepResponse(step));
    }

    private static Dictionary<string, string[]> ActualErrors(Dictionary<string, JsonElement> actual,
        List<PlannedValue> planned)
    {
        Dictionary<string, string[]> errors = [];

        foreach ((string key, JsonElement value) in actual)
        {
            if (planned.All(p => p.Key != key))
            {
                errors[$"Actual.{key}"] = [$"The step has no planned value '{key}'."];
            }
            else if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out _))
            {
                errors[$"Actual.{key}"] = ["Must be a number."];
            }
        }

        return errors;
    }
}
