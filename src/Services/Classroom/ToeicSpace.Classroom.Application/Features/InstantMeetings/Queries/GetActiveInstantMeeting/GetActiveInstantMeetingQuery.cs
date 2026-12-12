using ToeicSpace.Classroom.Application.DTOs.InstantMeetings;

namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Queries.GetActiveInstantMeeting;

public sealed record GetActiveInstantMeetingQuery(Guid ClassId, Guid ActorId, string Role) : IRequest<InstantMeetingDto?>;
