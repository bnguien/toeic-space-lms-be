using ToeicSpace.Identity.Application.DTOs.Users;


namespace ToeicSpace.Identity.Application.Features.Users.Commands.CreateUser;

public sealed record CreateUserCommand(
    Guid ActorId,
    string FullName,
    string Email,
    string? Phone,
    string Role) : IRequest<CreateUserResult>;
