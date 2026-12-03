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
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record SourceDetail(Guid Id, string? Title, int? QuestionCount, int? DurationMinutes,
        IReadOnlyList<JsonElement>? Items);

    private sealed record Problem(string? Code, string? Detail);

    public async Task<AssessmentSourceDto?> GetPublishedSourceAsync(AssignmentKind kind, Guid sourceId,
        CancellationToken ct)
    {
        var path = kind == AssignmentKind.Test ? $"api/v1/tests/{sourceId:D}" : $"api/v1/practice-sets/{sourceId:D}";
        return await SendAsync(new HttpRequestMessage(HttpMethod.Get, Url(path)), async response =>
        {
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            EnsureSuccess(response, path);
            var detail = await response.Content.ReadFromJsonAsync<SourceDetail>(Json, ct);
            return detail is null || detail.Id != sourceId ? null : ToSource(kind, detail);
        }, ct);
    }

    public Task<PracticePoolDto> GetPracticePoolAsync(int part, IReadOnlyList<int> levels,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
    {
        const string path = "api/v1/practice-sets/pool";
        var request = AsTeacher(HttpMethod.Post, path,
            new { part = PartName(part), levels, excludeSetIds = usedSetIds });
        return SendAsync(request, async response =>
        {
            EnsureSuccess(response, path);
            return await response.Content.ReadFromJsonAsync<PracticePoolDto>(Json, ct)
                ?? throw Unavailable("Assessment returned an empty practice pool.");
        }, ct);
    }

    public Task<AssessmentSourceDto> DrawPracticeSetAsync(string title, PracticeDrawInput draw,
        IReadOnlyCollection<Guid> usedSetIds, CancellationToken ct)
    {
        const string path = "api/v1/practice-sets/draws";
        var request = AsTeacher(HttpMethod.Post, path, new
        {
            title,
            part = PartName(draw.Part),
            count = draw.Count,
            levels = draw.Levels ?? [],
            excludeSetIds = usedSetIds
        });
        return SendAsync(request, async response =>
        {
            if (response.StatusCode == HttpStatusCode.Conflict
                && (await response.Content.ReadFromJsonAsync<Problem>(Json, ct))?.Code == "practice_pool_short")
                throw new ClassRuleException("practice_pool_short",
                    "Not enough questions left that this class has not been given.", 409);
            EnsureSuccess(response, path);
            var detail = await response.Content.ReadFromJsonAsync<SourceDetail>(Json, ct);
            return (detail is null ? null : ToSource(AssignmentKind.PracticeSet, detail))
                ?? throw Unavailable("Assessment returned an invalid practice set.");
        }, ct);
    }

    private static string PartName(int part) => $"Part{part}";

    private static AssessmentSourceDto? ToSource(AssignmentKind kind, SourceDetail detail) =>
        string.IsNullOrWhiteSpace(detail.Title)
            ? null
            : new AssessmentSourceDto(kind, detail.Id, detail.Title.Trim(),
                detail.QuestionCount ?? detail.Items?.Count ?? 0, detail.DurationMinutes ?? 0);

    private Uri Url(string path)
    {
        var baseUrl = options.Value.BaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw Unavailable("Assessment integration is not configured.");
        return new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), path);
    }

    private HttpRequestMessage AsTeacher(HttpMethod method, string path, object body)
    {
        var request = new HttpRequestMessage(method, Url(path)) { Content = JsonContent.Create(body, options: Json) };
        if (AuthenticationHeaderValue.TryParse(httpContext.HttpContext?.Request.Headers.Authorization,
                out var authorization))
            request.Headers.Authorization = authorization;
        return request;
    }

    private void EnsureSuccess(HttpResponseMessage response, string path)
    {
        if (response.IsSuccessStatusCode) return;
        logger.LogError("Assessment call {Path} failed with {Status}", path, (int)response.StatusCode);
        throw Unavailable("Assessment is temporarily unavailable.");
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, Func<HttpResponseMessage, Task<T>> read,
        CancellationToken ct)
    {
        using (request)
        {
            try
            {
                using var response = await http.SendAsync(request, ct);
                return await read(response);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                                           || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogError(ex, "Assessment call {Path} failed", request.RequestUri?.AbsolutePath);
                throw Unavailable("Assessment is temporarily unavailable.");
            }
        }
    }

    private static ClassRuleException Unavailable(string message) => new("assessment_unavailable", message, 503);
}
