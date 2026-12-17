using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingUnread;

/// <summary>Unread totals for the navbar badge.</summary>
public sealed record GetMessagingUnreadQuery(ClassroomActor Actor) : IRequest<MessagingUnreadDto>;
