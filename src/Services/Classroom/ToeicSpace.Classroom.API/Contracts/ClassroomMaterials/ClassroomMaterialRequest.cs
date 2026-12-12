namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Request payload for creating or replacing a classroom material.</summary>
public sealed record ClassroomMaterialRequest(
    string Title,
    string? Description,
    string Kind,
    Guid? ClassSessionId,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status);
