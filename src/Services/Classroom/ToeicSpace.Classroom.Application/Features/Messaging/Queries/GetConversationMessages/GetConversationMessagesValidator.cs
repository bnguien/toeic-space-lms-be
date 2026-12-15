namespace ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversationMessages;

public sealed class GetConversationMessagesValidator : AbstractValidator<GetConversationMessagesQuery>
{
    public GetConversationMessagesValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Before).GreaterThan(0).When(x => x.Before.HasValue);
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}
