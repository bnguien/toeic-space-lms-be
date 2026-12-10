namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record TrendPointDto(
    DateTime At,
    double ScorePercent,
    string AssignmentTitle);
