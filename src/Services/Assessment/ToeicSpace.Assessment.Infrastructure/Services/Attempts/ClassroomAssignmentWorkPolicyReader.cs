using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ToeicSpace.Assessment.Application.Interfaces.Security;
using ToeicSpace.Assessment.Domain.Exceptions;

namespace ToeicSpace.Assessment.Infrastructure.Services.Attempts;

public sealed class ClassroomAssignmentWorkPolicyReader(HttpClient client, IConfiguration configuration)
    : IAssignmentWorkPolicyReader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true
    };

    public async Task<AssignmentWorkPolicy> GetAsync(Guid assignmentId, CancellationToken ct)
    {
        var url = configuration["Classroom:BaseUrl"];
        var key = configuration["InternalApi:Key"];
        if (!Uri.TryCreate(url?.TrimEnd('/') + "/", UriKind.Absolute, out var origin) ||
            origin.Scheme is not ("http" or "https") || string.IsNullOrWhiteSpace(key) || key.Length < 32)
            throw Unavailable();

        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(origin, $"api/v1/internal/assignment-policies/{assignmentId:D}"));
        request.Headers.Add("X-Internal-Api-Key", key);
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return new(null, false);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            return await response.Content.ReadFromJsonAsync<AssignmentWorkPolicy>(Json, ct) ?? throw Unavailable();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw Unavailable();
        }
    }

    private static AppException Unavailable() =>
        new(ErrorType.ServiceUnavailable, "The assignment policy is temporarily unavailable.", "assignment_policy_unavailable");
}
