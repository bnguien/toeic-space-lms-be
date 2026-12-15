using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingContacts;

public sealed record GetMessagingContactsQuery(ClassroomActor Actor) : IRequest<IReadOnlyList<MessagingContactDto>>;
