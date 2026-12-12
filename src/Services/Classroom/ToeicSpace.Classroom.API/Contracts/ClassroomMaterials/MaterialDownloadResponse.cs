namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Response containing a temporary download URL for a classroom material.</summary>
public sealed record MaterialDownloadResponse(string DownloadUrl);
