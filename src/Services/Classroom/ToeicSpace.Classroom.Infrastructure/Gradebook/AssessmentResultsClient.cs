using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Gradebook;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Gradebook;

public sealed class AssessmentResultsOptions
{
    public const string SectionName = "Assessment";
    public string? BaseUrl { get; set; }
    public string? InternalApiKey { get; set; }
}

/// <summary>Calls Assessment's internal endpoint. Failures surface as 503 so the UI never shows silently wrong numbers.</summary>
public sealed class AssessmentResultsClient(
    HttpClient http, AssessmentResultsOptions options, ILogger<AssessmentResultsClient> logger) : IAssessmentResultsClient
{
    public const string HeaderName = "X-Internal-Api-Key";
    private const int UserBatch = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Source(string Kind, Guid Id);
    private sealed record Request(Guid[] UserIds, Source[] Sources);

    public async Task<IReadOnlyList<AssessmentAttempt>> GetAttemptsAsync(
        IReadOnlyCollection<Guid> userIds, IReadOnlyCollection<GradebookSourceRef> sources, CancellationToken ct)
    {
        if (userIds.Count == 0 || sources.Count == 0) return [];
        if (string.IsNullOrWhiteSpace(options.BaseUrl) || string.IsNullOrWhiteSpace(options.InternalApiKey))
            throw Unavailable("Assessment integration is not configured.");

        var payload = sources.Select(s => new Source(s.Kind.ToString(), s.Id)).ToArray();
        var result = new List<AssessmentAttempt>();
        foreach (var batch in userIds.Distinct().Chunk(UserBatch))
        {
            using var message = new HttpRequestMessage(HttpMethod.Post,
                new Uri(new Uri(options.BaseUrl.TrimEnd('/') + "/"), "api/v1/internal/gradebook/attempts"))
            {
                Content = JsonContent.Create(new Request(batch, payload), options: Json)
            };
            message.Headers.Add(HeaderName, options.InternalApiKey);
            try
            {
                using var response = await http.SendAsync(message, ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogError("Assessment gradebook call failed with {Status}", (int)response.StatusCode);
                    throw Unavailable("Assessment results are temporarily unavailable.");
                }

                result.AddRange(await response.Content.ReadFromJsonAsync<List<AssessmentAttempt>>(Json, ct) ?? []);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Assessment gradebook call failed");
                throw Unavailable("Assessment results are temporarily unavailable.");
            }
        }

        return result;
    }

    private static ClassRuleException Unavailable(string message) => new("assessment_unavailable", message, 503);
}
