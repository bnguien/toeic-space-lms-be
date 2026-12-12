namespace ToeicSpace.Identity.Application.DTOs.Users;

public sealed record CreateUserResult(ManagedUserDetailResult User, bool ActivationEmailSent);
