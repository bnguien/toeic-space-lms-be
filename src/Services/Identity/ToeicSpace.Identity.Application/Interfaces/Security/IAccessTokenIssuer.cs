using ToeicSpace.Identity.Application.Models;
using ToeicSpace.Identity.Domain.Entities;

namespace ToeicSpace.Identity.Application.Interfaces.Security;

public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(User user, DateTimeOffset issuedAt);

    /// <summary>
    /// Read-only token for the AI assistant (scope agent.read, role Admin): it can call GET endpoints only.
    /// </summary>
    /// <param name="actor">
    /// Who the assistant acts for (validated X-On-Behalf-Of). Written to the <c>act</c> claim for audit only;
    /// it never changes the role or scope of the token. Null leaves the claim out.
    /// </param>
    IssuedAccessToken IssueForAgent(Guid subjectId, DateTimeOffset issuedAt, TimeSpan lifetime, string? actor = null);

    /// <summary>
    /// Delegated token the AI assistant uses on behalf of a teacher: <c>sub</c> = the teacher, role Teacher,
    /// scope agent.act, <c>act = { sub: agentSubjectId }</c>, lifetime at most 5 minutes. Services accept it on reads
    /// and on the writes of <c>AgentAccess:ActAllowlist</c>, with the teacher's own permissions.
    /// The caller must have checked that the teacher exists, is active and has role Teacher.
    /// </summary>
    IssuedAccessToken IssueForTeacherDelegate(
        Guid teacherId, Guid agentSubjectId, DateTimeOffset issuedAt, TimeSpan lifetime);
}
