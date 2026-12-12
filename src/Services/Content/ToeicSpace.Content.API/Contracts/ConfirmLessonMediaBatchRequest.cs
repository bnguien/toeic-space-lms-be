namespace ToeicSpace.Content.API.Contracts;

public sealed record ConfirmLessonMediaBatchRequest(IReadOnlyList<string> Keys);
