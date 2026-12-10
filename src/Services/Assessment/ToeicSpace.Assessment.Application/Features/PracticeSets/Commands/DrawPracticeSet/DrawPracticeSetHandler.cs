using Microsoft.Extensions.Logging;
using ToeicSpace.Assessment.Application.Common.Querying;
using ToeicSpace.Assessment.Application.DTOs.PracticeSets;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;
using ToeicSpace.Assessment.Application.Interfaces.Security;
using ToeicSpace.Assessment.Application.Mappings;
using ToeicSpace.Assessment.Application.Services;
using ToeicSpace.Assessment.Domain.Rules;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Commands.DrawPracticeSet;

public sealed class DrawPracticeSetHandler(
    IAssessmentDbContext context,
    PracticePool pool,
    ICurrentUserService currentUser,
    ILogger<DrawPracticeSetHandler> logger) : IRequestHandler<DrawPracticeSetCommand, PracticeSetDetailDto>
{
    // ETS pacing: Listening 45 min / 100 questions, Reading 75 min / 100 questions.
    private const double ListeningMinutesPerQuestion = 0.45;
    private const double ReadingMinutesPerQuestion = 0.75;

    public async Task<PracticeSetDetailDto> Handle(DrawPracticeSetCommand request, CancellationToken cancellationToken)
    {
        PracticeSetAuthorization.EnsureCanCreate(currentUser);
        var levels = request.Levels ?? [];
        var snapshot = await pool.ReadAsync(request.Part, request.ExcludeSetIds ?? [], cancellationToken);
        var candidates = snapshot.For(levels);
        var questionIds = PracticePool.Draw(candidates, request.Count, Random.Shared)
            ?? throw AppException.Conflict(
                $"Only {candidates.Count} questions are left for this selection.", ErrorCodes.PracticePoolShort);

        var practiceSetId = Guid.NewGuid();
        return await context.ExecutePracticeSetUpdateAsync(practiceSetId, async () =>
        {
            await context.LockPracticeContentAsync(questionIds, cancellationToken);
            var minutes = ToeicPartRules.GetSection(request.Part) == ToeicSection.Listening
                ? ListeningMinutesPerQuestion
                : ReadingMinutesPerQuestion;
            var practiceSet = new ToeicPracticeSet
            {
                Id = practiceSetId,
                Code = $"CLASS-{practiceSetId:N}".ToUpperInvariant(),
                Title = request.Title.Trim(),
                Description = levels.Count == 0 ? null : $"Levels {string.Join(", ", levels.Order())}",
                Kind = PracticeSetKind.Assignment,
                Part = request.Part,
                DurationMinutes = Math.Max(1, (int)Math.Ceiling(questionIds.Count * minutes)),
                Status = ContentStatus.Active,
                CreatedByUserId = currentUser.UserId
            };
            await PracticeSetPublishingGuard.EnsureValidAsync(
                context, practiceSet, questionIds, cancellationToken, lockContent: false);

            practiceSet.Items = questionIds.Select((questionId, index) => new ToeicPracticeSetItem
            {
                PracticeSetId = practiceSetId,
                QuestionId = questionId,
                OrderIndex = index
            }).ToList();
            context.ToeicPracticeSets.Add(practiceSet);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Drew practice set {PracticeSetId}: Part {Part}, {QuestionCount} questions, {Excluded} sets excluded",
                practiceSetId, (int)request.Part, questionIds.Count, request.ExcludeSetIds?.Count ?? 0);
            return practiceSet.ToDetailDto(await context.LoadItemsAsync(practiceSetId, cancellationToken));
        }, cancellationToken);
    }
}
