namespace ToeicSpace.Classroom.API.Contracts.Schedules;

public sealed record CancelRangeRequest(DateTime From, DateTime To, string Reason);
