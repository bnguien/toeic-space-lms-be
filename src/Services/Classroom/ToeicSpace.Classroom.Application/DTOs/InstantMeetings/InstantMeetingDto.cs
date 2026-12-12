using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.DTOs.InstantMeetings;

public sealed record InstantMeetingDto(Guid Id, Guid ClassId, Guid TeacherId, string Status,
    string? MeetingUrl, DateTime CreatedAt, DateTime? EndedAt, bool CanEnd, bool ConferenceEndConfirmed)
{
    public static InstantMeetingDto From(InstantMeeting meeting, bool teacher) =>
        new(meeting.Id, meeting.ClassId, meeting.TeacherId, meeting.IsActive ? "Active" : "Ended",
            meeting.IsActive ? meeting.MeetingUrl : null, DateTime.SpecifyKind(meeting.CreatedAt, DateTimeKind.Utc),
            meeting.EndedAt is { } end ? DateTime.SpecifyKind(end, DateTimeKind.Utc) : null,
            teacher && meeting.IsActive, meeting.ConferenceEndConfirmed);
}
