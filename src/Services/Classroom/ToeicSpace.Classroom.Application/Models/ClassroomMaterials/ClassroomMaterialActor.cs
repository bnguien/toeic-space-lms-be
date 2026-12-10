namespace ToeicSpace.Classroom.Application.Models.ClassroomMaterials;

public sealed record ClassroomMaterialActor(Guid UserId, bool IsAdmin, bool IsTeacher, bool IsUser);
