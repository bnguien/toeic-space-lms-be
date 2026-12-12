using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Services.Assessment;

public sealed class AssessmentOptions
{
    public const string SectionName = "Assessment";

    /// <summary>Assessment API root inside the service network, e.g. <c>http://assessment-api:8080/</c>.</summary>
    public string? BaseUrl { get; set; }
}

/// <summary>
/// Catalog checks call Assessment's public detail endpoints without a user token: anonymous callers only see
/// published content, which is exactly the rule for what a class may be assigned. Pool calls forward the
/// signed-in teacher's token, so Assessment applies its own content-manager rule and records who drew the set.
/// </summary>
public sealed class AssessmentCatalogClient(
    HttpClient http,
    IOptions<AssessmentOptions> options,
    IHttpContextAccessor httpContext,
    ILogger<AssessmentCatalogClient> logger) : IAssessmentCatalogClient
{
    internal static readonly TimeSpan RequestBudget = TimeSpan.FromSeconds(10);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions PoolJson = new(Json)
    {
        RespectRequiredConstructorParameters = true
    };

    private sealed record SourceDetail(Guid Id, string? Title, int? QuestionCount, int? DurationMinutes,
        IReadOnlyList<JsonElement>? Items);

    private sealed record Problem(string? Code, string? Detail);

    public async Task<AssessmentSourceDto?> GetPublishedSourceAsync(AssignmentKind kind, Guid sourceId,
        CancellationToken ct)
    {
        const string operation = "catalog_detail";
        var path = kind == AssignmentKind.Test ? $"api/v1/tests/{sourceId:D}" : $"api/v1/practice-sets/{sourceId:D}";
        return await SendAsync(new HttpRequestMessage(HttpMethod.Get, Url(path)), operation, async (response, budget) =>
        {
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            AssessmentHttpErrors.EnsureSuccess(response, logger, operation);
            var detail = await response.Content.ReadFromJsonAsync<SourceDetail>(Json, budget);
            return detail is not null && detail.Id == sourceId && ToSource(kind, detail) is { } source
                ? source
                : throw AssessmentHttpErrors.Failure(logger, operation, "invalid_payload");
        }, ct);
    }

    public Task<PracticePoolDto> GetPracticePoolAsync(int part, IReadOnlyList<int> levels,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
    {
        const string path = "api/v1/practice-sets/pool";
        const string operation = "practice_pool";
        var request = AsTeacher(HttpMethod.Post, path,
            new { part = PartName(part), levels, excludeSetIds = usedSetIds });
        return SendAsync(request, operation, async (response, budget) =>
        {
            AssessmentHttpErrors.EnsureSuccess(response, logger, operation);
            var pool = await response.Content.ReadFromJsonAsync<PracticePoolDto>(PoolJson, budget);
            return pool?.Levels is not null
                ? pool
                : throw AssessmentHttpErrors.Failure(logger, operation, "invalid_payload");
        }, ct);
    }

    public Task<AssessmentSourceDto> DrawPracticeSetAsync(string title, PracticeDrawInput draw,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
    {
        const string path = "api/v1/practice-sets/draws";
        const string operation = "practice_draw";
        var request = AsTeacher(HttpMethod.Post, path, new
        {
            title,
            part = PartName(draw.Part),
            count = draw.Count,
            levels = draw.Levels ?? [],
            excludeSetIds = usedSetIds
        });
        return SendAsync(request, operation, async (response, budget) =>
        {
            if (response.StatusCode == HttpStatusCode.Conflict
                && (await response.Content.ReadFromJsonAsync<Problem>(Json, budget))?.Code == "practice_pool_short")
                throw new ClassRuleException("practice_pool_short",
                    "Not enough questions left that this class has not been given.", 409);
            AssessmentHttpErrors.EnsureSuccess(response, logger, operation);
            var detail = await response.Content.ReadFromJsonAsync<SourceDetail>(Json, budget);
            return (detail is null ? null : ToSource(AssignmentKind.PracticeSet, detail))
                ?? throw AssessmentHttpErrors.Failure(logger, operation, "invalid_payload");
        }, ct);
    }

    private static string PartName(int part) => $"Part{part}";

    private static AssessmentSourceDto? ToSource(AssignmentKind kind, SourceDetail detail)
    {
        var questionCount = detail.QuestionCount ?? detail.Items?.Count;
        return detail.Id != Guid.Empty && !string.IsNullOrWhiteSpace(detail.Title)
            && questionCount is >= 0 && detail.DurationMinutes is >= 0
            ? new AssessmentSourceDto(kind, detail.Id, detail.Title.Trim(),
                questionCount.Value, detail.DurationMinutes.Value)
            : null;
    }

    private Uri Url(string path)
    {
        var baseUrl = options.Value.BaseUrl;
        if (!AssessmentHttpErrors.TryBaseUri(baseUrl, out var baseUri))
            throw AssessmentHttpErrors.Failure(logger, "catalog", "configuration");
        return new Uri(baseUri, path);
    }

    private HttpRequestMessage AsTeacher(HttpMethod method, string path, object body)
    {
        var request = new HttpRequestMessage(method, Url(path)) { Content = JsonContent.Create(body, options: Json) };
        if (AuthenticationHeaderValue.TryParse(httpContext.HttpContext?.Request.Headers.Authorization,
                out var authorization))
            request.Headers.Authorization = authorization;
        return request;
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, string operation, Func<HttpResponseMessage, CancellationToken, Task<T>> read,
        CancellationToken ct)
    {
        using (request)
        {
            try
            {
                using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
                budget.CancelAfter(RequestBudget);
                using var response = await http.SendAsync(request, budget.Token);
                return await read(response, budget.Token);
            }
            catch (Exception ex) when (AssessmentHttpErrors.IsDownstreamFailure(ex, ct))
            {
                throw AssessmentHttpErrors.FromException(logger, operation, ex);
            }
        }
    }
}
