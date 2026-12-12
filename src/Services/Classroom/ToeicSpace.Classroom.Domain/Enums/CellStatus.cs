namespace ToeicSpace.Classroom.Domain.Enums;

public enum CellStatus
{
    NotStarted = 0,
    Completed = 1,
    Late = 2,
    Overdue = 3,
    /// <summary>Completed, but the score is not published to the student yet. Never carries a score.</summary>
    Pending = 4,
    Submitted = 5
}
