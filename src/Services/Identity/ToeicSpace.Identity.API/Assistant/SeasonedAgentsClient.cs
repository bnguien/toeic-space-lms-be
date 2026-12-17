using System.Net.Http.Json;

namespace ToeicSpace.Identity.API.Assistant;

public sealed record ActingAdmin(string Id, string Email);

/// <summary>Who SeasonedAgents is acting for: user id, email and the acting role sent in X-Hv-Acting-Role.</summary>
public sealed record ActingUser(string Id, string Email, string Role);

/// <summary>Values of X-Hv-Acting-Role.</summary>
public static class ActingRoles
{
    public const string Admin = "admin";

    public const string Teacher = "teacher";
}

public sealed record AssistantReply(int Status, string Body);

/// <summary>
/// Calls SeasonedAgents for the signed-in administrator or teacher: the integration key decides the organisation, the
/// acting headers say who is asking and in which role. Answers are capped at 1 MB.
/// </summary>
public sealed class SeasonedAgentsClient(HttpClient http, SeasonedAgentsOptions options)
{
    private const int MaxAnswerBytes = 1_048_576;

    public bool Enabled => !string.IsNullOrWhiteSpace(options.ClientKey) && http.BaseAddress is not null;

    /// <summary>The teacher lane is configured: a teacher key (or the shared key) and a base URL.</summary>
    public bool TeacherEnabled => !string.IsNullOrWhiteSpace(KeyFor(ActingRoles.Teacher)) && http.BaseAddress is not null;

    /// <summary>The integration key sent for an acting role: teachers use the teacher key when one is configured.</summary>
    private string? KeyFor(string role)
        => role == ActingRoles.Teacher && !string.IsNullOrWhiteSpace(options.TeacherClientKey)
            ? options.TeacherClientKey
            : options.ClientKey;

    /// <summary>The admin "Ask AI" panel: acting role <c>admin</c>.</summary>
    public Task<AssistantReply> SendAsync(
        HttpMethod method, string path, object? body, ActingAdmin admin, CancellationToken cancellationToken)
        => SendAsync(method, path, body, new ActingUser(admin.Id, admin.Email, ActingRoles.Admin), cancellationToken);

    public async Task<AssistantReply> SendAsync(
        HttpMethod method, string path, object? body, ActingUser actor, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path.TrimStart('/'));
        request.Headers.TryAddWithoutValidation("X-Hv-Client-Key", KeyFor(actor.Role));
        request.Headers.TryAddWithoutValidation("X-Hv-Acting-User", actor.Id);
        request.Headers.TryAddWithoutValidation("X-Hv-Acting-Email", actor.Email);
        request.Headers.TryAddWithoutValidation("X-Hv-Acting-Role", actor.Role);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16_384];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxAnswerBytes)
            {
                throw new HttpRequestException("The assistant answer is too large.");
            }

            buffer.Write(chunk, 0, read);
        }

        return new AssistantReply((int)response.StatusCode, System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
