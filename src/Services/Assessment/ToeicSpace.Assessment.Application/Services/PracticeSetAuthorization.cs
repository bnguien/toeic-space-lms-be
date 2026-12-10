using ToeicSpace.Assessment.Application.Interfaces.Security;

namespace ToeicSpace.Assessment.Application.Services;

public static class PracticeSetAuthorization
{
    public static void EnsureCanCreate(ICurrentUserService user)
    {
        if (!user.IsAuthenticated || !user.CanManageContent || !user.UserId.HasValue)
        {
            throw AppException.Forbidden("Only authenticated Teachers and Admins can manage practice sets.");
        }
    }

    public static void EnsureCanManage(ToeicPracticeSet practiceSet, ICurrentUserService user)
    {
        EnsureCanCreate(user);

        if (!user.IsAdmin && practiceSet.CreatedByUserId != user.UserId)
        {
            throw AppException.Forbidden("Teachers can only manage practice sets they created.");
        }

        // Students may already practise a class draw; it is fixed once drawn.
        if (practiceSet.Kind == PracticeSetKind.Assignment)
        {
            throw AppException.Conflict("A practice set drawn for a class cannot be changed.",
                ErrorCodes.PracticeSetReadOnly);
        }
    }
}
