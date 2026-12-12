using System.Text.Json.Serialization;

namespace ToeicSpace.BuildingBlocks.Messaging.Events;

[JsonConverter(typeof(JsonStringEnumConverter<LmsActivity>))]
public enum LmsActivity
{
    StudentEnrolled,
    StudentWithdrawn,
    TeacherAssigned,
    TeacherUnassigned,
    ClassTeacherChanged,
    ClassStarted,
    ClassCompleted,
    ScheduleCreated,
    SessionAdded,
    SessionUpdated,
    SessionCancelled,
    MeetChanged,
    AttendanceAbsent,
    AttendanceAdjusted,
    ClassUpdated,
    StudentsJoined,
    AccountActivated,
    AccountSuspended,
    AccountUnlocked,
    PasswordChanged,
    RoleChanged,
    GrammarCommentReplied = 25,
    GradePublished,
    GradeUnpublished,
    AssignmentOverdue,
    ClassroomMaterialAdded,
    ClassroomMaterialPublished,
    AssignmentPublished,
    ClassPaused,
    ClassResumed,
    AssignmentFilesSubmitted,
    AssignmentFeedbackPublished,
    InstantMeetingStarted,
    InstantMeetingEnded,
    ClassPostCreated,
    ClassPostReplyCreated,
}

// Recipient IDs are Identity subjects. Detail contains only user-visible context.
public sealed record LmsActivityIntegrationEvent(LmsActivity Activity, Guid[] RecipientIds,
    Guid? RelatedEntityId, string Detail) : IIntegrationEvent
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClassroomPostActivity? Post { get; init; }
    public string? NavigationPath { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
}
