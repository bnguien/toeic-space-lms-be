using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.CreateInstantMeeting;

public sealed record CreateInstantMeetingCommand(Guid ClassId, Guid ActorId) : IRequest<InstantMeetingDto>;
