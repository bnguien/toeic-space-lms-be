namespace ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;

/// <summary>Request payload for updating a classroom material's publication status.</summary>
public sealed record ClassroomMaterialStatusRequest(string Status);
