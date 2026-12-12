using ToeicSpace.Content.Domain.Enums;

namespace ToeicSpace.Content.API.Contracts;

public sealed record PresignLessonMediaRequest(LessonUploadKind Kind, string FileName,
    string ContentType, long SizeBytes);
