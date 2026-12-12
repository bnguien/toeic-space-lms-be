using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Services.Assessment;

internal static class AssessmentHttpErrors
{
    internal static bool TryBaseUri(string? value, [NotNullWhen(true)] out Uri? uri)
        => Uri.TryCreate(value?.Trim().TrimEnd('/') + "/", UriKind.Absolute, out uri)
            && uri.Scheme is "http" or "https";

    internal static void EnsureSuccess(HttpResponseMessage response, ILogger logger, string operation)
    {
        if (response.IsSuccessStatusCode) return;
        var category = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "downstream_authentication",
            HttpStatusCode.Forbidden => "downstream_authorization",
            HttpStatusCode.NotFound => "downstream_not_found",
            HttpStatusCode.TooManyRequests => "downstream_rate_limit",
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => "downstream_timeout",
            var status when AssessmentResilienceHandler.IsTransient(status) => "downstream_unavailable",
            _ => "unexpected_status"
        };
        throw Failure(logger, operation, category, (int)response.StatusCode);
    }

    internal static bool IsDownstreamFailure(Exception exception, CancellationToken callerToken)
        => !callerToken.IsCancellationRequested &&
            exception is HttpRequestException or OperationCanceledException or TimeoutException
                or JsonException or NotSupportedException or AssessmentCircuitOpenException;

    internal static ClassRuleException FromException(ILogger logger, string operation, Exception exception)
        => Failure(logger, operation, exception switch
        {
            OperationCanceledException or TimeoutException => "timeout",
            AssessmentCircuitOpenException => "circuit_open",
            JsonException or NotSupportedException => "invalid_payload",
            HttpRequestException => "transport",
            _ => "unexpected_failure"
        });

    internal static ClassRuleException Failure(ILogger logger, string operation, string category, int? status = null)
    {
        logger.LogWarning("Downstream {DownstreamService} {Operation} failed: {FailureCategory}, status {DownstreamStatus}, trace {TraceId}",
            "Assessment", operation, category, status, Activity.Current?.TraceId.ToString());
        return new ClassRuleException("assessment_unavailable", "Assessment is temporarily unavailable.", 503);
    }
}
