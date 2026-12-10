using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

public sealed record ClassroomMaterialDto(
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
    string? AccessUrl)
{
    public static ClassroomMaterialDto From(ClassroomMaterial material, string? accessUrl = null) =>
        new(material.Id, material.ClassId, material.ClassSessionId, material.Title, material.Description,
            material.Kind, material.FileName, material.ContentType, material.SizeBytes, material.ExternalUrl,
            material.Status, material.CreatedAt, material.UpdatedAt, accessUrl);
}

public sealed record ClassroomMaterialUploadDto(
    string ObjectKey,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record ClassroomMaterialDownloadDto(string DownloadUrl);
