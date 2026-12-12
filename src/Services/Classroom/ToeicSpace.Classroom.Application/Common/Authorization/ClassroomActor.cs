namespace ToeicSpace.Classroom.Application.Common.Authorization;

public sealed record ClassroomActor(
    Guid UserId,
    bool IsAdmin,
    bool IsTeacher,
    bool IsUser)
{
    public bool IsStaff => IsAdmin || IsTeacher;
}
