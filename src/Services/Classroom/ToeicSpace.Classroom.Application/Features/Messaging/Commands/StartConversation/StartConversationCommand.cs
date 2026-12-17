using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;

/// <summary>Get-or-create the conversation between the actor and <paramref name="UserId"/>.</summary>
public sealed record StartConversationCommand(ClassroomActor Actor, Guid UserId) : IRequest<ConversationDto>;
