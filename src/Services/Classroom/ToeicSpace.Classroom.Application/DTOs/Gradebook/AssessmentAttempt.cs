namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

/// <summary>A completed attempt as reported by the Assessment service.</summary>
public sealed record AssessmentAttempt(
    Guid AttemptId,
    Guid UserId,
    Guid? TestId,
    Guid? PracticeSetId,
    string Mode,
    string Title,
    DateTime StartTime,
    DateTime? EndTime,
    int DurationSeconds,
    int TotalScore,
    int ListeningScore,
    int ReadingScore,
    int TotalCorrect,
    int TotalQuestions,
    Guid? AssignmentId,
    string Status)
{
    public DateTime SubmittedAt => EndTime ?? StartTime;
}
