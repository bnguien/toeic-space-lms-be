namespace ToeicSpace.Classroom.API.DTOs;

/// <summary>Response returned after a classroom material file is uploaded.</summary>
public sealed record MaterialUploadResponse(
    string ObjectKey,
    string FileName,
    string ContentType,
    long SizeBytes);

/// <summary>Response containing a temporary download URL for a classroom material.</summary>
public sealed record MaterialDownloadResponse(string DownloadUrl);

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

/// <summary>Request payload for updating a classroom material's publication status.</summary>
public sealed record ClassroomMaterialStatusRequest(string Status);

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
