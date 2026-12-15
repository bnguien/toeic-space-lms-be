using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;

public sealed record SendMessageCommand(ClassroomActor Actor, Guid ConversationId, string? Content) : IRequest<MessageDto>;
