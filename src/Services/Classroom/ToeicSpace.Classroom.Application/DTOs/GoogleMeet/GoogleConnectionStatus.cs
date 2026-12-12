namespace ToeicSpace.Classroom.Application.DTOs.GoogleMeet;

public sealed record GoogleConnectionStatus(bool Connected, string? Email, DateTime? ConnectedAt);
