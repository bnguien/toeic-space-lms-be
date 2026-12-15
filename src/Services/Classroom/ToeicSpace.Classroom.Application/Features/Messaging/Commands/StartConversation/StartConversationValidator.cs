namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;

public sealed class StartConversationValidator : AbstractValidator<StartConversationCommand>
{
    public StartConversationValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}
