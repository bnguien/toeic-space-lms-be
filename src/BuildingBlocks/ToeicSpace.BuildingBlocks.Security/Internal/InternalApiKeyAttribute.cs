using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ToeicSpace.BuildingBlocks.Security.Internal;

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

        if (string.IsNullOrWhiteSpace(configured) || configured.Length < MinimumKeyLength)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
            return Task.CompletedTask;
        }

        var supplied = context.HttpContext.Request.Headers[HeaderName];
        if (supplied.Count != 1 || string.IsNullOrWhiteSpace(supplied[0]) || !Matches(configured, supplied[0]!))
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
