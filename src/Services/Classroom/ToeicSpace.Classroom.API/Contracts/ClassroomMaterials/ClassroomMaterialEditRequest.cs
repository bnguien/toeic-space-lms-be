namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Request payload for editing a classroom material.</summary>
public sealed record ClassroomMaterialEditRequest(
    string Title,
    string? Description,
    Guid? ClassSessionId,
    string Kind,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status);
