using ToeicSpace.Classroom.Application.DTOs.Posts;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IClassroomRealtime
{
    Task PublishAsync(PostChangeKind kind, PostChange change);
}
