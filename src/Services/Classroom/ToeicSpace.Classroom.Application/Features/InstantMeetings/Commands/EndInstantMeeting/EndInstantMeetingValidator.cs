namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.EndInstantMeeting;

public sealed class EndInstantMeetingValidator : AbstractValidator<EndInstantMeetingCommand>
{
    public EndInstantMeetingValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.MeetingId).NotEmpty();
    }
}
