using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;

public sealed record SetPostPinCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, bool IsPinned) : IRequest<Unit>;
