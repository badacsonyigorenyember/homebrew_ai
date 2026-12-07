using System.Net;

using HomebrewApp.Security;

namespace HomebrewApp.Tests.Security;

[Collection(nameof(ApiCollection))]
public class ApiKeyFilterTests(ApiFactory factory)
{
    [Fact]
    public async Task Request_WithoutApiKey_Returns401Problem()
    {
        var client = factory.CreateClientWithoutApiKey();

        var response = await client.GetAsync("/api/batches");

        response.AssertProblem(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_WithWrongKey_Returns401Problem()
    {
        var client = factory.CreateClientWithoutApiKey();
        client.DefaultRequestHeaders.Add(ApiKeyFilter.HeaderName, "wrong-api-key");

        var response = await client.GetAsync("/api/batches");

        response.AssertProblem(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_WithRightKey_Returns200()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/batches");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
