using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Classroom.API.Contracts.Messaging;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.MarkConversationRead;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversation;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversationMessages;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversations;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingContacts;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingUnread;

namespace ToeicSpace.Classroom.API.Controllers;

/// <summary>
/// 1-to-1 teacher/student messages. Available in every environment (not part of the Posts preview); the Gateway
/// exposes it as /classroom/api/v1/messaging/**. Every id of a person or conversation is checked against the caller.
/// Sending and get-or-create are rate limited per user (429 <c>rate_limited</c>).
/// </summary>
[ApiController]
[Route("api/v1/messaging")]
[Authorize(Policy = AuthorizationPolicies.MessagingAccess)]
public sealed class MessagingController(ISender sender) : ControllerBase
{
    public const int DefaultPageSize = 30;

    private ClassroomActor Actor => User.GetClassroomActor();

    [HttpGet("conversations")]
    public Task<IReadOnlyList<ConversationDto>> Conversations(CancellationToken ct) =>
        sender.Send(new GetConversationsQuery(Actor), ct);

    [HttpPost("conversations")]
    [MessagingRateLimit(MessagingRateLimit.Start)]
    public Task<ConversationDto> Start(StartConversationRequest body, CancellationToken ct) =>
        sender.Send(new StartConversationCommand(Actor, body.UserId), ct);

    [HttpGet("conversations/{conversationId:guid}")]
    public Task<ConversationDto> Conversation(Guid conversationId, CancellationToken ct) =>
        sender.Send(new GetConversationQuery(Actor, conversationId), ct);

    [HttpGet("conversations/{conversationId:guid}/messages")]
    public Task<MessagePageDto> Messages(Guid conversationId, CancellationToken ct, long? before = null,
        int limit = DefaultPageSize) =>
        sender.Send(new GetConversationMessagesQuery(Actor, conversationId, before, limit), ct);

    [HttpPost("conversations/{conversationId:guid}/messages")]
    [MessagingRateLimit(MessagingRateLimit.Send)]
    public async Task<IActionResult> Send(Guid conversationId, SendMessageRequest body, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new SendMessageCommand(Actor, conversationId, body.Content), ct));

    [HttpPut("conversations/{conversationId:guid}/read")]
    public async Task<IActionResult> Read(Guid conversationId, CancellationToken ct)
    {
        await sender.Send(new MarkConversationReadCommand(Actor, conversationId), ct);
        return NoContent();
    }

    [HttpGet("contacts")]
    public Task<IReadOnlyList<MessagingContactDto>> Contacts(CancellationToken ct) =>
        sender.Send(new GetMessagingContactsQuery(Actor), ct);

    [HttpGet("unread")]
    public Task<MessagingUnreadDto> Unread(CancellationToken ct) =>
        sender.Send(new GetMessagingUnreadQuery(Actor), ct);
}
