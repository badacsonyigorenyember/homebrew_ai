using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using HomebrewApp.Data;
using HomebrewApp.Features.Batches;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace HomebrewApp.Tests.Features.Batches;

[Collection(nameof(ApiCollection))]
public class BatchEndpointsTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions s_plannedOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true
    };

    [Fact]
    public async Task CreateBatch_TwiceOnEmptyTable_NumbersOneAndTwo()
    {
        await DeleteAllBatches();

        var client = factory.CreateClient();

        var first = await CreateTestBatch(client);
        var second = await CreateTestBatch(client);

        Assert.Equal(1, first.Number);
        Assert.Equal(2, second.Number);
    }

    [Fact]
    public async Task CreateBatch_FromRecipe_CopiesItems()
    {
        await DeleteAllBatches();

        var batch = await CreateTestBatch(factory.CreateClient());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var rawRecipeItems = await context.RecipeItems
                .Where(ri => ri.RecipeId == batch.RecipeId)
                .OrderBy(ri => ri.Id)
                .ToListAsync();
            var recipeItems = rawRecipeItems.Select(ri => (ri.Id, ri.IngredientId, ri.RawName, ri.Usage, ri.TimeMin,
                ri.Percentage, ri.Amount, ri.Unit));

            var rawBatchItems = await context.BatchItems
                .Where(bi => bi.BatchId == batch.Id)
                .OrderBy(bi => bi.SourceItemId)
                .ToListAsync();
            var batchItems = rawBatchItems.Select(bi => ((long)bi.SourceItemId!, bi.IngredientId, bi.RawName, bi.Usage,
                bi.TimeMin, bi.Percentage, bi.Amount, bi.Unit));

            Assert.Equal(recipeItems, batchItems);
        }

        await DeleteBatch(batch.Id);
    }

    [Fact]
    public async Task CreateBatch_RecipeItemChangedAfterwards_BatchItemKeepsItsValue()
    {
        var batch = await CreateTestBatch(factory.CreateClient());
        var item = batch.Items.First();
        Assert.NotNull(item.SourceItemId);

        await using var conn = new NpgsqlConnection(factory.AdminConnectionString);
        await conn.OpenAsync();
        await using var transaction = await conn.BeginTransactionAsync();

        await using (var command = new NpgsqlCommand("UPDATE app.recipe_item SET amount = amount + 1 WHERE id = @id;",
                         conn,
                         transaction))
        {
            command.Parameters.AddWithValue("id", item.SourceItemId);
            var numberOfChangedRows = await command.ExecuteNonQueryAsync();

            Assert.Equal(1, numberOfChangedRows);
        }

        await using (var command = new NpgsqlCommand("SELECT amount FROM app.batch_item WHERE id = @id;",
                         conn,
                         transaction))
        {
            command.Parameters.AddWithValue("id", item.Id);
            var amount = await command.ExecuteScalarAsync();

            Assert.Equal(item.Amount, amount);
        }

        await transaction.RollbackAsync();
        await DeleteBatch(batch.Id);
    }

    [Fact]
    public async Task CreateBatch_RecipeWithoutProcess_Returns400Problem()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var recipeId = await context.Recipes
            .Where(r => r.Process == null)
            .Select(r => r.Id)
            .SingleAsync();

        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/batches",
            new CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026, 11, 25)));
        var content = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("process", content?.Detail);
    }

    [Fact]
    public async Task CreateBatch_UnknownRecipe_Returns404Problem()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/batches",
            new CreateBatchRequest(long.MaxValue, "Test name 1", new DateOnly(2026, 11, 25)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CreateBatch_WithoutNameAndBrewDate_Returns400PerField()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var recipeId = await context.Recipes
            .Where(r => r.Process == null)
            .Select(r => r.Id)
            .SingleAsync();

        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/batches",
            new CreateBatchRequest(recipeId, null, null));
        var content = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(content);
        Assert.Equal(2, content.Errors.Count);
        Assert.Contains("Name", content.Errors);
        Assert.Contains("BrewDate", content.Errors);
    }

    [Fact]
    public async Task ListBatches_AfterCreate_ContainsTheBatch()
    {
        await DeleteAllBatches();

        var client = factory.CreateClient();

        var batch = await CreateTestBatch(client);

        var listResponse = await client.GetFromJsonAsync<IEnumerable<BatchSummaryResponse>>("/api/batches");

        Assert.NotNull(listResponse);
        Assert.Contains(batch.Id, listResponse.Select(b => b.Id));

        await DeleteBatch(batch.Id);
    }

    [Fact]
    public async Task CreateBatch_FromRecipe_SavesItsBrewDaySteps()
    {
        long recipeId;
        string process;
        decimal og;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var recipe = await context.Recipes.SingleAsync(r => r.Process != null);
            recipeId = recipe.Id;
            process = recipe.Process!;
            og = recipe.OG!.Value;
        }

        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/batches",
            new CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026, 11, 29)));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var batch = await response.Content.ReadFromJsonAsync<BatchResponse>();
        Assert.NotNull(batch);

        var expected = BrewDaySteps.Generate(BrewProcess.Read(process), og);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var steps = await context.BatchSteps.Where(s => s.BatchId == batch.Id)
                .OrderBy(s => s.Position)
                .ToListAsync();

            Assert.Equal(expected.Select(s => s.Title), steps.Select(s => s.Title));
            Assert.Equal(expected.Select(s => s.Source), steps.Select(s => s.Source));
            Assert.Equal(Enumerable.Range(0, expected.Count), steps.Select(s => s.Position));
            Assert.All(steps, s =>
            {
                Assert.Equal("brew_day", s.Phase);
                Assert.Equal(new DateOnly(2026, 11, 29), s.StepDate);
            });
            Assert.Equal(expected.SelectMany(s => s.PlannedValues),
                steps.SelectMany(s => JsonSerializer.Deserialize<List<PlannedValue>>(s.Planned, s_plannedOptions)!));
        }

        await DeleteBatch(batch.Id);
    }

    [Fact]
    public async Task GetBatch_AfterCreate_ReturnsItsItemsByKindAndItsBrewDaySteps()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var batch = await GetBatch(client, created.Id);

        Assert.Equal("Test name 1", batch.Name);
        Assert.Equal(["Caramel 30 Malt", "Pale Ale Malt"], batch.Items.Fermentables.Select(f => f.RawName).Order());
        Assert.Equal(["Cascade", "Citra", "Columbus"], batch.Items.Hops.Select(h => h.RawName).Order());
        Assert.Equal(["SafAle US-05"], batch.Items.Yeast.Select(y => y.RawName));
        Assert.Empty(batch.Items.Extras);

        Assert.Equal(Enumerable.Range(0, 14), batch.Steps.Select(s => s.Position));
        Assert.All(batch.Steps, s => Assert.Null(s.DoneAt));

        await DeleteBatch(batch.Id);
    }

    [Fact]
    public async Task GetBatch_UnknownId_Returns404Problem()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/batches/{long.MaxValue}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UpdateStep_DoneTrue_SetsDoneAtToNow()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var stepId = (await GetBatch(client, created.Id)).Steps[0].Id;
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        var response = await PatchStep(client, created.Id, stepId, new UpdateStepRequest(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var step = await response.Content.ReadFromJsonAsync<BatchStepResponse>();
        Assert.NotNull(step);

        Assert.Equal(now, step.DoneAt);
        Assert.Equal(now, (await GetBatch(client, created.Id)).Steps[0].DoneAt);

        await DeleteBatch(created.Id);
    }

    [Fact]
    public async Task UpdateStep_DoneFalse_ClearsDoneAt()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var stepId = (await GetBatch(client, created.Id)).Steps[0].Id;

        await PatchStep(client, created.Id, stepId, new UpdateStepRequest(true));
        var response = await PatchStep(client, created.Id, stepId, new UpdateStepRequest(false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var step = await response.Content.ReadFromJsonAsync<BatchStepResponse>();
        Assert.NotNull(step);

        Assert.Null(step.DoneAt);
        Assert.Null((await GetBatch(client, created.Id)).Steps[0].DoneAt);

        await DeleteBatch(created.Id);
    }

    [Fact]
    public async Task UpdateStep_StepOfAnotherBatch_Returns404Problem()
    {
        var client = factory.CreateClient();
        var firstBatch = await CreateTestBatch(client);
        var secondBatch = await CreateTestBatch(client);
        var stepOfSecond = (await GetBatch(client, secondBatch.Id)).Steps[0].Id;

        var response = await PatchStep(client, firstBatch.Id, stepOfSecond, new UpdateStepRequest(true));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null((await GetBatch(client, secondBatch.Id)).Steps[0].DoneAt);

        await DeleteAllBatches();
    }

    [Fact]
    public async Task UpdateStep_ActualAndNote_AreSaved()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var rest = (await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest");

        var response = await PatchStep(
            client,
            created.Id,
            rest.Id,
            new { actual = new { temp_c = 67, minutes = 60 }, note = "Overshot strike temp" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var saved = (await GetBatch(client, created.Id)).Steps.Single(s => s.Id == rest.Id);

        Assert.Equal(new Dictionary<string, decimal> { ["temp_c"] = 67m, ["minutes"] = 60m }, saved.Actual);
        Assert.Equal("Overshot strike temp", saved.Note);

        await DeleteBatch(created.Id);
    }

    [Fact]
    public async Task UpdateStep_UnknownActualKey_Returns400ForThatKey()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var rest = (await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest");

        var response = await PatchStep(
            client,
            created.Id,
            rest.Id,
            new { actual = new { bogus = 1 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);

        Assert.Equal(["Actual.bogus"], problem.Errors.Keys);
        Assert.Empty((await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest").Actual);

        await DeleteBatch(created.Id);
    }

    [Fact]
    public async Task UpdateStep_ActualAsString_Returns400MustBeANumber()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var rest = (await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest");

        var response = await PatchStep(
            client,
            created.Id,
            rest.Id,
            new { actual = new { temp_c = "60" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);

        Assert.Equal(["Must be a number."], problem.Errors["Actual.temp_c"]);
        Assert.Empty((await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest").Actual);

        await DeleteBatch(created.Id);
    }

    [Fact]
    public async Task GetBatch_OGStepHasActual_ReturnsItAsMeasuredOG()
    {
        var client = factory.CreateClient();
        var created = await CreateTestBatch(client);
        var batch = await GetBatch(client, created.Id);
        var measureOg = (await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "Measure OG");

        Assert.Null(batch.MeasuredOG);

        await PatchStep(
            client,
            created.Id,
            measureOg.Id,
            new { actual = new { og = 1.044 } });

        Assert.Equal(1.044m, (await GetBatch(client, created.Id)).MeasuredOG);

        await DeleteBatch(created.Id);
    }

    private async Task<BatchResponse> CreateTestBatch(HttpClient client)
    {
        long recipeId;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            recipeId = await context.Recipes
                .Where(r => r.Process != null)
                .Select(r => r.Id)
                .SingleAsync();
        }

        var response = await client.PostAsJsonAsync("/api/batches",
            new CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026, 12, 05)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var batch = await response.Content.ReadFromJsonAsync<BatchResponse>();
        Assert.NotNull(batch);

        return batch;
    }

    private async Task DeleteBatch(long id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await context.Batches.Where(b => b.Id == id).ExecuteDeleteAsync();
    }

    private async Task DeleteAllBatches()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await context.Batches.ExecuteDeleteAsync();
    }

    private Task<HttpResponseMessage> PatchStep<T>(HttpClient client, long batchId, long stepId, T request) =>
        client.PatchAsJsonAsync($"/api/batches/{batchId}/steps/{stepId}", request);

    private static async Task<BatchDetailResponse> GetBatch(HttpClient client, long id)
    {
        var batch = await client.GetFromJsonAsync<BatchDetailResponse>($"/api/batches/{id}");
        Assert.NotNull(batch);

        return batch;
    }
}
