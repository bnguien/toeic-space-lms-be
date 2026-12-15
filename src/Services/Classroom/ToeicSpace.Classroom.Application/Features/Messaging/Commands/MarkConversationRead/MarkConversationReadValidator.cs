namespace ToeicSpace.Classroom.Application.Features.Messaging.Commands.MarkConversationRead;

public sealed class MarkConversationReadValidator : AbstractValidator<MarkConversationReadCommand>
{
    public MarkConversationReadValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
    }
}
