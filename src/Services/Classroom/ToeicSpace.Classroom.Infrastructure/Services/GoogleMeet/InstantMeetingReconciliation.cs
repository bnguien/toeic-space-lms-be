using System.Net;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Services.GoogleMeet;

public sealed partial class GoogleMeetOperations
{
    [DisableConcurrentExecution(60)]
    public async Task ReconcileInstantMeetingsAsync(CancellationToken ct)
    {
        var ids = await db.InstantMeetings.Where(x => x.EndedAt == null).Select(x => x.Id).ToListAsync(ct);
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await ReconcileSpaceAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Could not reconcile instant meeting {MeetingId}: {Reason}", id, ex.GetType().Name);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task ReconcileSpaceAsync(Guid id, CancellationToken ct)
    {
        var meeting = await db.InstantMeetings.SingleOrDefaultAsync(x => x.Id == id && x.EndedAt == null, ct);
        if (meeting == null) return;
        if (meeting.MeetingUrl == null)
        {
            // A crashed worker may have created an unpublished space. Never replay spaces.create.
            if (meeting.CreatedAt > Now.AddMinutes(-5)) return;
            meeting.EndedAt = Now;
        }
        else if (!await db.Classes.AnyAsync(x => x.Id == meeting.ClassId &&
                     x.Status == Domain.Enums.ClassStatus.Active, ct) ||
                 !await db.ClassInstructors.AnyAsync(x => x.ClassId == meeting.ClassId &&
                     x.TeacherId == meeting.TeacherId && x.UnassignedAt == null, ct) ||
                 !await db.Teachers.AnyAsync(x => x.TeacherId == meeting.TeacherId && x.IsEligible, ct))
        {
            meeting.EndedAt = Now;
        }
        else
        {
            try
            {
                using var response = await SendMeetAsync(meeting, HttpMethod.Get, meeting.SpaceName!, ct);
                if (response.StatusCode == HttpStatusCode.NotFound)
                    meeting.EndedAt = Now;
                else
                {
                    response.EnsureSuccessStatusCode();
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    if (json.RootElement.GetProperty("name").GetString() != meeting.SpaceName) return;
                    if (json.RootElement.TryGetProperty("activeConference", out var conference) &&
                        conference.ValueKind == JsonValueKind.Object)
                        meeting.ConferenceObserved = true;
                    else if (meeting.ConferenceObserved)
                        meeting.EndedAt = Now;
                }
            }
            catch (ClassRuleException ex) when (ex.Code is "credential_revoked" or "google_connection_required" or "google_meet_scope_missing")
            {
                meeting.EndedAt = Now;
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
