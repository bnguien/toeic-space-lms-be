namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Queries.GetActiveInstantMeeting;

public sealed class GetActiveInstantMeetingValidator : AbstractValidator<GetActiveInstantMeetingQuery>
{
    public GetActiveInstantMeetingValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
