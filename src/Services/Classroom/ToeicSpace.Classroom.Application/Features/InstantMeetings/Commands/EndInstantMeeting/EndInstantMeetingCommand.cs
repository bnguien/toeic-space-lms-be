using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.EndInstantMeeting;

public sealed record EndInstantMeetingCommand(Guid ClassId, Guid ActorId, Guid MeetingId) : IRequest<InstantMeetingDto>;
