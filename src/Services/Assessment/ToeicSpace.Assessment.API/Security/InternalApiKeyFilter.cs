using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ToeicSpace.Assessment.API.Security;

/// <summary>
/// Service-to-service authentication: the caller must send the shared key in <c>X-Internal-Api-Key</c>.
/// Fails closed (503) when no key is configured and compares in constant time otherwise.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "X-Internal-Api-Key";
    public const string ConfigurationKey = "InternalApi:Key";
    private const int MinimumKeyLength = 32;

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var configured = context.HttpContext.RequestServices
            .GetRequiredService<IConfiguration>()[ConfigurationKey];

        if (string.IsNullOrEmpty(configured) || configured.Length < MinimumKeyLength)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
            return Task.CompletedTask;
        }

        var supplied = context.HttpContext.Request.Headers[HeaderName].ToString();
        if (!Matches(configured, supplied))
        {
            context.Result = new UnauthorizedResult();
            return Task.CompletedTask;
        }

        return next();
    }

    public static bool Matches(string configured, string supplied)
    {
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(configured));
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(supplied));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
