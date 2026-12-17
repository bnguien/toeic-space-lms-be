using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;

public sealed class SendMessageValidator : AbstractValidator<SendMessageCommand>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Content).Cascade(CascadeMode.Stop)
            .Must(x => !string.IsNullOrWhiteSpace(x)).WithMessage("Message must not be empty.")
            .Must(x => x!.Trim().Length <= Message.MaxLength)
            .WithMessage($"Message must be at most {Message.MaxLength} characters.")
            .Must(MessagingAccess.Plain).WithMessage("Message contains unsupported characters.");
    }
}
