using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversationMessages;

/// <summary>Newest <paramref name="Limit"/> messages, or those older than sequence <paramref name="Before"/>.</summary>
public sealed record GetConversationMessagesQuery(ClassroomActor Actor, Guid ConversationId, long? Before, int Limit)
    : IRequest<MessagePageDto>;
