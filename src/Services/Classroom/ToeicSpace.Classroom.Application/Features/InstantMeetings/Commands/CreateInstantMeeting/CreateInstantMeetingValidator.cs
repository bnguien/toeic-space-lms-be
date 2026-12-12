namespace ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.CreateInstantMeeting;

public sealed class CreateInstantMeetingValidator : AbstractValidator<CreateInstantMeetingCommand>
{
    public CreateInstantMeetingValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
