namespace ToeicSpace.Classroom.Application.DTOs.GoogleMeet;

public sealed record MeetStatus(string Status, string? ErrorCode, bool CanJoin);
