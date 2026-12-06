using System.Security.Cryptography;
using System.Text;

namespace HomebrewApp.Security;

public class ApiKeyFilter(string apiKey) : IEndpointFilter
{
    public const string HeaderName = "X-Api-Key";

    private readonly byte[] _expected = Encoding.UTF8.GetBytes(apiKey);

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var header = context.HttpContext.Request.Headers[HeaderName].ToString();

        if (!CryptographicOperations.FixedTimeEquals(_expected, Encoding.UTF8.GetBytes(header)))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Missing or wrong API key",
                detail: "Send the API key in the X-Api-Key header.");
        }

        return await next(context);
    }
}
