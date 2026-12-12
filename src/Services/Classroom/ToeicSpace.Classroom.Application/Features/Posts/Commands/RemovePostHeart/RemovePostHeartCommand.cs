using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Posts;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostHeart;

public sealed record RemovePostHeartCommand(Guid ClassId, ClassroomActor Actor, Guid PostId) : IRequest<PostHeartDto>;
