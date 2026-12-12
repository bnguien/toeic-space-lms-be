using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Hubs;

public interface IClassroomClient
{
    Task PostCreated(PostChange change);
    Task PostUpdated(PostChange change);
    Task PostDeleted(PostChange change);
    Task PostVisibilityChanged(PostChange change);
    Task PostPinnedChanged(PostChange change);
    Task PostReplyPermissionChanged(PostChange change);
    Task PostHeartChanged(PostChange change);
    Task PostReplyCreated(PostChange change);
    Task PostReplyUpdated(PostChange change);
    Task PostReplyDeleted(PostChange change);
}

[Authorize(Policy = AuthorizationPolicies.PostAccess)]
public sealed class ClassroomHub(ClassroomRealtime subscriptions, ILogger<ClassroomHub> logger) : Hub<IClassroomClient>
{
    public const string Path = "/hubs/classroom";

    public async Task JoinClassroom(Guid classId)
    {
        try
        {
            await subscriptions.JoinAsync(classId, Context.ConnectionId, Context.User!.GetClassroomActor(), Context.ConnectionAborted);
            logger.LogInformation("Joined classroom {ClassId}", classId);
        }
        catch (ClassRuleException)
        {
            logger.LogWarning("Denied classroom join {ClassId}", classId);
            throw new HubException("classroom_access_denied");
        }
    }

    public Task LeaveClassroom(Guid classId) => subscriptions.LeaveAsync(classId, Context.ConnectionId);

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        subscriptions.Disconnect(Context.ConnectionId);
        if (exception != null) logger.LogWarning("Classroom connection closed: {Failure}", exception.GetType().Name);
        return base.OnDisconnectedAsync(exception);
    }
}
