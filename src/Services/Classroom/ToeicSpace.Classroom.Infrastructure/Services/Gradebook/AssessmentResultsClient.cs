using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Infrastructure.Services.Assessment;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

/// <summary>Calls Assessment's internal endpoint. Failures surface as 503 so the UI never shows silently wrong numbers.</summary>
public sealed class AssessmentResultsClient(
    HttpClient http, AssessmentResultsOptions options, ILogger<AssessmentResultsClient> logger) : IAssessmentResultsClient
{
    public const string HeaderName = "X-Internal-Api-Key";
    internal static readonly TimeSpan RequestBudget = TimeSpan.FromSeconds(15);
    private const int UserBatch = 500;
    private const int AssignmentBatch = 200;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                type =>
                {
                    if (type.Type != typeof(AssessmentAttempt)) return;
                    // Assessment omits null IDs/EndTime, but must send the score and attempt metadata.
                    foreach (var property in type.Properties)
                        property.IsRequired = property.Set is not null && Nullable.GetUnderlyingType(property.PropertyType) is null;
                }
            }
        }
    };

    private sealed record Source(string Kind, Guid Id, Guid AssignmentId);
    private sealed record Request(Guid[] UserIds, Source[] Sources);

    public async Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(
        IReadOnlyCollection<Guid> userIds, IReadOnlyCollection<GradebookSourceRef> sources, CancellationToken ct)
    {
        if (userIds.Count == 0 || sources.Count == 0) return [];
        const string operation = "gradebook_attempts";
        if (!AssessmentHttpErrors.TryBaseUri(options.BaseUrl, out var baseUri) || string.IsNullOrWhiteSpace(options.InternalApiKey))
            throw AssessmentHttpErrors.Failure(logger, operation, "configuration");

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(RequestBudget);
        var payload = sources.Select(s => new Source(s.Kind.ToString(), s.Id, s.AssignmentId)).ToArray();
        var result = new List<AssessmentAttempt>();
        foreach (var batch in userIds.Distinct().Chunk(UserBatch))
        foreach (var assignments in payload.Chunk(AssignmentBatch))
        {
            using var message = new HttpRequestMessage(HttpMethod.Post,
                new Uri(baseUri, "api/v1/internal/gradebook/attempts"))
            {
                Content = JsonContent.Create(new Request(batch, assignments), options: Json)
            };
            message.Headers.Add(HeaderName, options.InternalApiKey);
            try
            {
                using var response = await http.SendAsync(message, budget.Token);
                AssessmentHttpErrors.EnsureSuccess(response, logger, operation);
                var attempts = await response.Content.ReadFromJsonAsync<List<AssessmentAttempt>>(Json, budget.Token);
                if (attempts is null || attempts.Any(attempt => attempt is null ||
                    attempt.AttemptId == Guid.Empty || !batch.Contains(attempt.UserId) ||
                    string.IsNullOrWhiteSpace(attempt.Mode) || attempt.Title is null))
                    throw AssessmentHttpErrors.Failure(logger, operation, "invalid_payload");

                result.AddRange(attempts);
            }
            catch (Exception ex) when (AssessmentHttpErrors.IsDownstreamFailure(ex, ct))
            {
                throw AssessmentHttpErrors.FromException(logger, operation, ex);
            }
        }

        return result;
    }
}
