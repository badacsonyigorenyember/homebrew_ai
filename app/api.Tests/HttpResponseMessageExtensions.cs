using System.Net;

namespace HomebrewApp.Tests;

public static class HttpResponseMessageExtensions
{
    public static void AssertProblem(this HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
