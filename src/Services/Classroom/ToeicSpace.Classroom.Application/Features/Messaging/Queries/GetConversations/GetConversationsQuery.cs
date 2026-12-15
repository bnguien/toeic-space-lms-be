using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversations;

/// <summary>The actor's conversations, most recent activity first.</summary>
public sealed record GetConversationsQuery(ClassroomActor Actor) : IRequest<IReadOnlyList<ConversationDto>>;
