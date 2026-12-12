using Microsoft.Extensions.Logging;
using ToeicSpace.Identity.Application.DTOs.Users;
using ToeicSpace.Identity.Application.Features.Registration.Commands.Register;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Interfaces.Security;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Users.Commands.CreateUser;

public sealed class CreateUserHandler : IRequestHandler<CreateUserCommand, CreateUserResult>
{
    private readonly IUserRepository _userRepository;
    private readonly IAccountActivation _activation;
    private readonly ManagedUserReader _reader;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CreateUserHandler> _logger;

    public CreateUserHandler(
        IUserRepository userRepository,
        IAccountActivation activation,
        ManagedUserReader reader,
        TimeProvider timeProvider,
        ILogger<CreateUserHandler> logger)
    {
        _userRepository = userRepository;
        _activation = activation;
        _reader = reader;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreateUserResult> Handle(
        CreateUserCommand request,
        CancellationToken cancellationToken)
    {
        UserAdministrationRules.TryParseRole(request.Role, out var role);
        var email = IdentityNormalizer.NormalizeEmail(request.Email);
        var phone = IdentityNormalizer.NormalizePhone(request.Phone);

        // Deleted accounts keep their email, so an administrator restores them instead.
        if (await _userRepository.EmailExistsAsync(email, cancellationToken))
        {
            throw EmailTaken();
        }

        if (phone is not null &&
            await _userRepository.PhoneExistsAsync(phone, cancellationToken))
        {
            throw PhoneTaken();
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Email = email,
            Phone = phone,
            Role = role,
            Status = UserStatus.PendingActivation,
            CreatedAt = now
        };

        try
        {
            await _userRepository.AddAsync(user, cancellationToken);
            await _userRepository.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateUserException)
        {
            // Lost a race with a registration using the same email or phone.
            throw EmailTaken();
        }

        _logger.LogInformation(
            "Administrator {ActorId} created user {UserId} with role {Role}",
            request.ActorId,
            user.Id,
            user.Role);

        return new CreateUserResult(
            await _reader.ReadAsync(user, cancellationToken),
            await _activation.SendAsync(user.Id, cancellationToken));
    }

    private static AppException EmailTaken()
        => AppException.Conflict(
            "An account with this email already exists.",
            ErrorCodes.EmailAlreadyExists);

    private static AppException PhoneTaken()
        => AppException.Conflict(
            "An account with this phone number already exists.",
            ErrorCodes.PhoneAlreadyExists);
}
