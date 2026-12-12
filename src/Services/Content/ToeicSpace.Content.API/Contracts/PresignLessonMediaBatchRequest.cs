using ToeicSpace.Content.Application.DTOs.Lessons;

namespace ToeicSpace.Content.API.Contracts;

public sealed record PresignLessonMediaBatchRequest(IReadOnlyList<LessonUploadRequest> Files);
