using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversation;

/// <summary>One conversation of the actor (also an empty one opened by the other participant).</summary>
public sealed record GetConversationQuery(ClassroomActor Actor, Guid ConversationId) : IRequest<ConversationDto>;
