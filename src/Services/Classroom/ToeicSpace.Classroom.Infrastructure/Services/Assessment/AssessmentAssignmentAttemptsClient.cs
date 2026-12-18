using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

namespace ToeicSpace.Classroom.Infrastructure.Services.Assessment;

public sealed class AssessmentAssignmentAttemptsClient(HttpClient http, AssessmentResultsOptions options,
    ILogger<AssessmentAssignmentAttemptsClient> logger) : IAssessmentAssignmentAttemptsClient
{
    private const string Path = "api/v1/internal/assignment-attempts";
    private const string Closed = "assignment_closed";
    private const string NotOpen = "assignment_not_open";
    private const string LimitReached = "assignment_attempt_limit_reached";

    /// <summary>
    /// Starting a test copies its images and audio to R2 first: Assessment allows up to 240 s for a full test,
    /// and the web client waits 245 s. Usage reads keep the short catalog budget.
    /// </summary>
    internal static readonly TimeSpan StartBudget = TimeSpan.FromSeconds(245);

    public async Task<Guid> StartAsync(ClassAssignment assignment, Guid studentId, CancellationToken ct)
    {
        var response = await SendAsync<StartResponse>(HttpMethod.Post, $"{Path}/start", new
        {
            assignmentId = assignment.Id, studentId, assignment.SourceId, assignment.Kind, assignment.MaxAttempts
        }, ct);
        return response.AttemptId != Guid.Empty ? response.AttemptId
            : throw AssessmentHttpErrors.Failure(logger, "assignment_start", "invalid_payload");
    }

    public Task<AssignmentAttemptUsage> GetUsageAsync(Guid assignmentId, Guid studentId, CancellationToken ct) =>
        SendAsync<AssignmentAttemptUsage>(HttpMethod.Get, $"{Path}/{assignmentId:D}/students/{studentId:D}", null, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var start = method == HttpMethod.Post;
        var operation = start ? "assignment_start" : "assignment_usage";
        if (!AssessmentHttpErrors.TryBaseUri(options.BaseUrl, out var baseUri) ||
            string.IsNullOrWhiteSpace(options.InternalApiKey) || options.InternalApiKey.Length < 32)
            throw AssessmentHttpErrors.Failure(logger, operation, "configuration");

        using var request = new HttpRequestMessage(method, new Uri(baseUri, path));
        request.Headers.Add(AssessmentResultsClient.HeaderName, options.InternalApiKey);
        if (body is not null) request.Content = JsonContent.Create(body);
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(start ? StartBudget : AssessmentCatalogClient.RequestBudget);
            using var response = await http.SendAsync(request, budget.Token);
            if (start && response.StatusCode == HttpStatusCode.NotFound)
                throw new ClassRuleException("assignment_source_unavailable", "The assignment source is unavailable.", 409);
            if (start && response.StatusCode == HttpStatusCode.Conflict)
            {
                var code = (await response.Content.ReadFromJsonAsync<Problem>(cancellationToken: budget.Token))?.Code;
                if (code is LimitReached or Closed or NotOpen)
                    throw new ClassRuleException(code, code switch
                    {
                        Closed => "This assignment is closed.",
                        NotOpen => "This assignment is not open.",
                        _ => "The assignment attempt limit has been reached."
                    }, 409);
            }

            AssessmentHttpErrors.EnsureSuccess(response, logger, operation);
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: budget.Token)
                ?? throw AssessmentHttpErrors.Failure(logger, operation, "invalid_payload");
        }
        catch (Exception ex) when (AssessmentHttpErrors.IsDownstreamFailure(ex, ct))
        {
            throw AssessmentHttpErrors.FromException(logger, operation, ex);
        }
    }

    private sealed record StartResponse(Guid AttemptId);
    private sealed record Problem(string? Code);
}
