namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Classroom material data returned by the API.</summary>
public sealed record ClassroomMaterialView(
    Guid Id,
    Guid ClassId,
    Guid? ClassSessionId,
    string Title,
    string? Description,
    string Kind,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? AccessUrl);
