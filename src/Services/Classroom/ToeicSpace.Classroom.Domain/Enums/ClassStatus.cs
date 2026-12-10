namespace ToeicSpace.Classroom.Domain.Enums;

public enum ClassStatus
{
    Draft = 0,
    Active = 1,
    Completed = 2,
    Archived = 3,
    Deleted = 4,

    /// <summary>Temporarily stopped by its teacher or an Admin: no new work, scheduling or attempts; resumable.</summary>
    Paused = 5
}
