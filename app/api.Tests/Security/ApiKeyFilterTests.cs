using System.Net;

namespace HomebrewApp.Tests.Security;

[Collection(nameof(ApiCollection))]
public class ApiKeyFilterTests(ApiFactory factory)
{
    [Fact]
    public async Task Request_WithoutApiKey_Returns401Problem()
    {
        var client = factory.CreateClientWithoutApiKey();

        var response = await client.GetAsync("api/batches");

        response.AssertProblem(HttpStatusCode.Unauthorized);
    }
}
