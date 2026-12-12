namespace ToeicSpace.Assessment.Application.DTOs.Gradebook;

public sealed record GradebookAttemptDto(
    Guid AttemptId,
    Guid UserId,
    Guid? TestId,
    Guid? PracticeSetId,
    AttemptMode Mode,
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
    AttemptStatus Status);
