using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.MarkConversationRead;

/// <summary>Marks every message received so far as read. Idempotent.</summary>
public sealed record MarkConversationReadCommand(ClassroomActor Actor, Guid ConversationId) : IRequest<Unit>;
