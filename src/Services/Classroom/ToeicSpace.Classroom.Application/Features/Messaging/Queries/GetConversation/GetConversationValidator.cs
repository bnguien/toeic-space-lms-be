namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversation;

public sealed class GetConversationValidator : AbstractValidator<GetConversationQuery>
{
    public GetConversationValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
    }
}
