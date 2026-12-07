namespace HomebrewApp.Tests.Security;

[Collection(nameof(ApiCollection))]
public class CorsTests(ApiFactory factory)
{
    [Fact]
    public async Task Preflight_FromTauriOrigin_IsAllowed()
    {
        var client = factory.CreateClientWithoutApiKey();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/batches");
        request.Headers.Add("Origin", "tauri://localhost");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-api-key");

        var response = await client.SendAsync(request);

        Assert.Equal("tauri://localhost", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Contains("X-Api-Key", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Headers")));
    }

    [Fact]
    public async Task Preflight_FromAnotherOrigin_NotAllowed()
    {
        var client = factory.CreateClientWithoutApiKey();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/batches");
        request.Headers.Add("Origin", "http://other.example");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-api-key");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
