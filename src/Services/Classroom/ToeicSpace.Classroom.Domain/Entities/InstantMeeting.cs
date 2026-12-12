namespace ToeicSpace.Classroom.Domain.Entities;

public sealed class InstantMeeting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClassId { get; set; }
    public Guid TeacherId { get; set; }
    public Guid ConnectionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? SpaceName { get; set; }
    public string? MeetingUrl { get; set; }
    public bool ConferenceObserved { get; set; }
    public bool ConferenceEndConfirmed { get; set; }
    public bool IsActive => MeetingUrl != null && EndedAt == null;
}
