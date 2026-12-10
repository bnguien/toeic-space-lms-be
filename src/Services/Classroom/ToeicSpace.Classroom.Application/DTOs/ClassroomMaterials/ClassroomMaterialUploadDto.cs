namespace ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

public sealed record ClassroomMaterialUploadDto(
    string ObjectKey,
    string FileName,
    string ContentType,
    long SizeBytes);
