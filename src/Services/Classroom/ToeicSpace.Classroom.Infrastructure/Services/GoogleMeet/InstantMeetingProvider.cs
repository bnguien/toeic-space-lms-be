using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Services.GoogleMeet;

public sealed partial class GoogleMeetOperations : IInstantMeetingProvider
{
    private async Task<string> RefreshAccessAsync(Guid teacherId, Guid connectionId, string encryptedToken, CancellationToken ct)
    {
        using var tokenResponse = await clients.CreateClient("GoogleMeet").PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["refresh_token"] = Decrypt(encryptedToken), ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret, ["grant_type"] = "refresh_token"
            }), ct);
        if (tokenResponse.StatusCode == HttpStatusCode.BadRequest || tokenResponse.StatusCode == HttpStatusCode.Unauthorized)
        {
            var body = await tokenResponse.Content.ReadAsStringAsync(ct);
            var revoked = body.Contains("invalid_grant", StringComparison.Ordinal);
            if (revoked)
            {
                var connection = await db.TeacherGoogleConnections.SingleOrDefaultAsync(x => x.TeacherId == teacherId && x.ConnectionId == connectionId, ct);
                if (connection is not null)
                {
                    connection.RevokedAt = Now; connection.EncryptedRefreshToken = ""; connection.Version++;
                    await db.SaveChangesAsync(ct);
                }
            }
            throw new ClassRuleException(revoked ? "credential_revoked" : "google_token_rejected", "Google rejected the refresh token.", 409);
        }
        if (!tokenResponse.IsSuccessStatusCode)
        {
            throw new ClassRuleException("google_token_unavailable", "Google token service unavailable.", 503);
        }
        using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(ct));
        if (!token.RootElement.TryGetProperty("access_token", out var access) ||
            string.IsNullOrWhiteSpace(access.GetString()))
            throw new ClassRuleException("google_token_unavailable", "Google returned no access token.", 503);
        var accessToken = access.GetString()!;
        if (token.RootElement.TryGetProperty("refresh_token", out var rotated) &&
            !string.IsNullOrWhiteSpace(rotated.GetString()))
        {
            var connection = await db.TeacherGoogleConnections.SingleOrDefaultAsync(x =>
                x.TeacherId == teacherId && x.ConnectionId == connectionId && x.RevokedAt == null, ct);
            if (connection is not null)
            {
                connection.EncryptedRefreshToken = Encrypt(rotated.GetString()!);
                connection.Version++;
                await db.SaveChangesAsync(ct);
            }
        }
        if (token.RootElement.TryGetProperty("scope", out var scopes) &&
            scopes.GetString()?.Split(' ').Contains(MeetScope) != true)
            throw new ClassRuleException("google_meet_scope_missing", "Reconnect Google Meet with permission.", 409);
        return accessToken;
    }

    private async Task<HttpResponseMessage> SendMeetAsync(InstantMeeting meeting, HttpMethod method,
        string resource, CancellationToken ct)
    {
        var encrypted = await db.TeacherGoogleConnections.Where(x => x.TeacherId == meeting.TeacherId &&
            x.ConnectionId == meeting.ConnectionId && x.RevokedAt == null)
            .Select(x => x.EncryptedRefreshToken).SingleOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(encrypted))
            throw new ClassRuleException("google_connection_required", "Reconnect Google Meet.", 409);
        var token = await RefreshAccessAsync(meeting.TeacherId, meeting.ConnectionId, encrypted, ct);
        using var request = new HttpRequestMessage(method, "https://meet.googleapis.com/v2/" + resource);
        if (method == HttpMethod.Post)
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await clients.CreateClient("GoogleMeet").SendAsync(request, ct);
    }

    public async Task CreateSpaceAsync(InstantMeeting meeting, CancellationToken ct)
    {
        try
        {
            using var response = await SendMeetAsync(meeting, HttpMethod.Post, "spaces", ct);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new ClassRuleException("google_meet_permission_denied", "Google denied space creation.", 403);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var name = json.RootElement.GetProperty("name").GetString();
            var url = json.RootElement.GetProperty("meetingUri").GetString();
            if (name?.StartsWith("spaces/", StringComparison.Ordinal) != true ||
                !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "meet.google.com")
                throw new JsonException();
            if (!await db.TeacherGoogleConnections.AnyAsync(x => x.TeacherId == meeting.TeacherId &&
                x.ConnectionId == meeting.ConnectionId && x.RevokedAt == null, ct))
                throw new ClassRuleException("google_connection_required", "Reconnect Google Meet.", 409);
            meeting.SpaceName = name;
            meeting.MeetingUrl = url;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException)
        {
            throw new ClassRuleException("google_meet_unavailable", "Could not confirm Google Meet creation.", 503);
        }
    }

    public async Task<bool> EndConferenceAsync(InstantMeeting meeting, CancellationToken ct)
    {
        try
        {
            using var response = await SendMeetAsync(meeting, HttpMethod.Post, meeting.SpaceName + ":endActiveConference", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Google conference end unconfirmed for {MeetingId}: {Reason}", meeting.Id, ex.GetType().Name);
            return false;
        }
    }
}
