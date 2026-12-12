namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Response returned after a classroom material file is uploaded.</summary>
public sealed record MaterialUploadResponse(
    string ObjectKey,
    string FileName,
    string ContentType,
    long SizeBytes);
