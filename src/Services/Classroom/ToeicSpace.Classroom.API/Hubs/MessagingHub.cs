using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Hubs;

public interface IMessagingClient
{
    Task MessageCreated(MessagingChange change);
    Task ConversationRead(MessagingChange change);
}

/// <summary>
/// Personal messaging channel. Unlike ClassroomHub it is mapped in every environment (outside the Posts preview):
/// a connection is bound to the JWT subject and only receives changes of conversations that user takes part in.
/// There are no client-to-server methods.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.MessagingAccess)]
public sealed class MessagingHub(MessagingRealtime connections, ILogger<MessagingHub> logger) : Hub<IMessagingClient>
{
    public const string Path = "/hubs/messages";

    public override async Task OnConnectedAsync()
    {
        try
        {
            var actor = Context.User!.GetClassroomActor();
            MessagingAccess.AsTeacher(actor);
            connections.Add(Context.ConnectionId, actor.UserId);
        }
        catch (ClassRuleException)
        {
            logger.LogWarning("Denied messaging connection");
            Context.Abort();
            return;
        }
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        if (exception != null) logger.LogWarning("Messaging connection closed: {Failure}", exception.GetType().Name);
        return base.OnDisconnectedAsync(exception);
    }
}
