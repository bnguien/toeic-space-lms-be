using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Security;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class MessagingRepository(ClassroomDbContext db, IMessageCipher cipher, ILogger<MessagingRepository> logger)
    : IMessagingRepository
{
    private const int MaxAttempts = 3;
    private const string Unknown = "Unknown";

    private sealed class Link
    {
        public Guid TeacherId { get; init; }
        public Guid StudentId { get; init; }
        public string ClassName { get; init; } = string.Empty;
    }

    private static DateTime Utc(DateTime date) => DateTime.SpecifyKind(date, DateTimeKind.Utc);
    private static DateTime? Utc(DateTime? date) => date.HasValue ? Utc(date.Value) : null;

    // MySQL datetime(6) keeps microseconds; trimming here keeps LastReadAt comparisons exact after a round trip.
    private static DateTime Now()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
    }

    /// <summary>Shown instead of a message that cannot be decrypted (tampered row, unknown or removed key).</summary>
    public const string UndecryptablePlaceholder = "[Không giải mã được tin nhắn]";

    // Content is stored encrypted (see IMessageCipher); every read path goes through here, the list preview included.
    private MessageDto Dto(Message m)
    {
        if (!cipher.TryDecrypt(m.Content, m.ConversationId, m.Sequence, out var content, out var keyId))
        {
            // Never log content or ciphertext: the message id and key id are enough to investigate.
            logger.LogWarning("Message {MessageId} could not be decrypted (key {KeyId}).", m.Id, keyId);
            content = UndecryptablePlaceholder;
        }
        return new(m.Id, m.ConversationId, m.SenderId, content, m.Sequence, Utc(m.CreatedAt));
    }

    /// <summary>
    /// Teacher/student pairs linked by a class right now: a current instructor (UnassignedAt null, as in
    /// ClassAccessService.EnsureStaffAsync) and an active enrollment (as in EnrollmentRepository.HasActiveAsync)
    /// of the same class that is not deleted.
    /// </summary>
    private IQueryable<Link> Links() =>
        from i in db.ClassInstructors
        where i.UnassignedAt == null
        join c in db.Classes on i.ClassId equals c.Id
        where c.Status != ClassStatus.Deleted
        join e in db.ClassEnrollments on c.Id equals e.ClassId
        where e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null && e.StudentId != i.TeacherId
        select new Link { TeacherId = i.TeacherId, StudentId = e.StudentId, ClassName = c.Name };

    public Task<bool> CanPairAsync(Guid teacherId, Guid studentId, CancellationToken ct) =>
        Links().AnyAsync(x => x.TeacherId == teacherId && x.StudentId == studentId, ct);

    public async Task<IReadOnlySet<Guid>> ReachableAsync(Guid userId, bool asTeacher, CancellationToken ct)
    {
        var query = asTeacher
            ? Links().Where(x => x.TeacherId == userId).Select(x => x.StudentId)
            : Links().Where(x => x.StudentId == userId).Select(x => x.TeacherId);
        return (await query.Distinct().ToListAsync(ct)).ToHashSet();
    }

    private sealed record Profile(string Name, string? AvatarUrl);

    private async Task<Func<Guid, string, Profile>> ProfilesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var teachers = await db.Teachers.AsNoTracking().Where(t => ids.Contains(t.TeacherId))
            .Select(t => new { t.TeacherId, t.Name, t.AvatarUrl }).ToDictionaryAsync(t => t.TeacherId, ct);
        var students = await db.Students.AsNoTracking().Where(s => ids.Contains(s.StudentId))
            .Select(s => new { s.StudentId, s.Name }).ToDictionaryAsync(s => s.StudentId, ct);
        return (id, role) =>
        {
            teachers.TryGetValue(id, out var teacher);
            students.TryGetValue(id, out var student);
            var name = role == ConversationParticipant.TeacherRole ? teacher?.Name ?? student?.Name : student?.Name ?? teacher?.Name;
            return new Profile(string.IsNullOrWhiteSpace(name) ? Unknown : name, teacher?.AvatarUrl);
        };
    }

    public async Task<List<MessagingContactDto>> ContactsAsync(Guid userId, bool asTeacher, CancellationToken ct)
    {
        var rows = await (asTeacher
                ? Links().Where(x => x.TeacherId == userId).Select(x => new { Other = x.StudentId, x.ClassName })
                : Links().Where(x => x.StudentId == userId).Select(x => new { Other = x.TeacherId, x.ClassName }))
            .ToListAsync(ct);
        var people = rows.Where(x => x.Other != userId).GroupBy(x => x.Other).ToList();
        if (people.Count == 0) return [];
        var ids = people.Select(x => x.Key).ToArray();
        var keys = ids.Select(id => Conversation.KeyFor(userId, id)).ToArray();
        var conversations = await db.Conversations.AsNoTracking().Where(c => keys.Contains(c.PairKey))
            .Select(c => new { c.PairKey, c.Id }).ToDictionaryAsync(c => c.PairKey, c => c.Id, ct);
        var role = asTeacher ? ConversationParticipant.StudentRole : ConversationParticipant.TeacherRole;
        var profile = await ProfilesAsync(ids, ct);
        return people.Select(group =>
            {
                var who = profile(group.Key, role);
                return new MessagingContactDto(group.Key, who.Name, who.AvatarUrl, role,
                    group.Select(x => x.ClassName).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    conversations.TryGetValue(Conversation.KeyFor(userId, group.Key), out var id) ? id : null);
            })
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id).ToList();
    }

    public Task<Conversation?> FindByPairAsync(string pairKey, CancellationToken ct) =>
        db.Conversations.Include(x => x.Participants).SingleOrDefaultAsync(x => x.PairKey == pairKey, ct);

    public Task<Conversation?> FindForParticipantAsync(Guid conversationId, Guid userId, CancellationToken ct) =>
        db.Conversations.Include(x => x.Participants)
            .SingleOrDefaultAsync(x => x.Id == conversationId && x.Participants.Any(p => p.UserId == userId), ct);

    public async Task<Conversation> CreateAsync(Conversation conversation, CancellationToken ct)
    {
        db.Conversations.Add(conversation);
        try
        {
            await db.SaveChangesAsync(ct);
            return conversation;
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            // Another request opened the same pair first: use that conversation.
            foreach (var participant in conversation.Participants) db.Entry(participant).State = EntityState.Detached;
            db.Entry(conversation).State = EntityState.Detached;
            return await FindByPairAsync(conversation.PairKey, ct) ?? throw new ClassRuleException(
                "unique_constraint", "A unique field conflicts with an existing record.", 409, ex);
        }
    }

    public async Task<MessageDto> AppendAsync(Guid conversationId, Guid senderId, string content, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var conversation = await db.Conversations.SingleAsync(x => x.Id == conversationId, ct);
            var now = Now();
            // CreatedAt never goes backwards inside a conversation, so sequence and time order agree.
            if (conversation.LastMessageAt is { } last && Utc(last) >= now) now = Utc(last).AddTicks(10);
            var sequence = conversation.LastSequence + 1;
            // Encrypted per attempt: the associated data includes the sequence, which a retry changes.
            var message = new Message
            {
                ConversationId = conversationId, SenderId = senderId,
                Content = cipher.Encrypt(content, conversationId, sequence), Sequence = sequence, CreatedAt = now
            };
            conversation.LastSequence = message.Sequence;
            conversation.LastMessageAt = now;
            conversation.Version = Guid.NewGuid();
            db.Messages.Add(message);
            try
            {
                await PersistenceExceptionTranslator.ExecuteAsync(() => db.SaveChangesAsync(ct));
                // The tracked entity keeps the ciphertext; the caller gets the plaintext it sent.
                return new MessageDto(message.Id, conversationId, senderId, content, sequence, now);
            }
            catch (ClassRuleException ex) when (attempt < MaxAttempts &&
                ex.Code is "concurrency_conflict" or "unique_constraint")
            {
                // A racing sender took this sequence number: read the conversation again and retry.
                db.Entry(message).State = EntityState.Detached;
                db.Entry(conversation).State = EntityState.Detached;
            }
        }
    }

    public Task<DateTime?> LatestMessageAtAsync(Guid conversationId, CancellationToken ct) =>
        db.Conversations.AsNoTracking().Where(x => x.Id == conversationId).Select(x => x.LastMessageAt).SingleOrDefaultAsync(ct);

    public async Task<List<ConversationDto>> ListAsync(Guid userId, IReadOnlySet<Guid> reachable, Guid? conversationId,
        CancellationToken ct)
    {
        var query = from p in db.ConversationParticipants.AsNoTracking()
                    where p.UserId == userId
                    join c in db.Conversations.AsNoTracking() on p.ConversationId equals c.Id
                    select new { c.Id, c.CreatedAt, c.CreatedBy, c.LastMessageAt, c.LastSequence, p.LastReadAt };
        query = conversationId is { } only
            ? query.Where(x => x.Id == only)
            : query.Where(x => x.LastMessageAt != null || x.CreatedBy == userId);
        var rows = await query.ToListAsync(ct);
        if (rows.Count == 0) return [];
        var ids = rows.Select(x => x.Id).ToArray();
        var others = await db.ConversationParticipants.AsNoTracking()
            .Where(p => ids.Contains(p.ConversationId) && p.UserId != userId)
            .Select(p => new { p.ConversationId, p.UserId, p.Role, p.LastReadAt })
            .ToDictionaryAsync(p => p.ConversationId, ct);
        var lasts = await (from m in db.Messages.AsNoTracking()
                           join c in db.Conversations.AsNoTracking() on m.ConversationId equals c.Id
                           where ids.Contains(c.Id) && m.Sequence == c.LastSequence
                           select m).ToDictionaryAsync(m => m.ConversationId, ct);
        var unread = await UnreadCountsAsync(userId, ct);
        var profile = await ProfilesAsync(others.Values.Select(x => x.UserId).Distinct().ToArray(), ct);
        var result = new List<ConversationDto>();
        foreach (var row in rows)
        {
            if (!others.TryGetValue(row.Id, out var other)) continue;
            var who = profile(other.UserId, other.Role);
            result.Add(new ConversationDto(row.Id, new ConversationUserDto(other.UserId, who.Name, who.AvatarUrl, other.Role),
                lasts.TryGetValue(row.Id, out var last) ? Dto(last) : null,
                unread.GetValueOrDefault(row.Id), Utc(row.LastReadAt), Utc(other.LastReadAt),
                reachable.Contains(other.UserId), Utc(row.CreatedAt), Utc(row.LastMessageAt ?? row.CreatedAt)));
        }
        return result.OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id).ToList();
    }

    private Task<Dictionary<Guid, int>> UnreadCountsAsync(Guid userId, CancellationToken ct) =>
        (from m in db.Messages.AsNoTracking()
         join p in db.ConversationParticipants.AsNoTracking() on m.ConversationId equals p.ConversationId
         where p.UserId == userId && m.SenderId != userId && (p.LastReadAt == null || m.CreatedAt > p.LastReadAt)
         group m by m.ConversationId into g
         select new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task<MessagePageDto> MessagesAsync(Guid conversationId, Guid userId, long? before, int limit,
        CancellationToken ct)
    {
        var query = db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId);
        if (before is { } cursor) query = query.Where(m => m.Sequence < cursor);
        var rows = await query.OrderByDescending(m => m.Sequence).Take(limit + 1).ToListAsync(ct);
        var hasMore = rows.Count > limit;
        var items = rows.Take(limit).Reverse().Select(Dto).ToList();
        var counterpartRead = await db.ConversationParticipants.AsNoTracking()
            .Where(p => p.ConversationId == conversationId && p.UserId != userId)
            .Select(p => p.LastReadAt).FirstOrDefaultAsync(ct);
        return new MessagePageDto(items, hasMore, hasMore ? items[0].Sequence : null, Utc(counterpartRead));
    }

    public async Task<MessagingUnreadDto> UnreadAsync(Guid userId, CancellationToken ct)
    {
        var counts = await UnreadCountsAsync(userId, ct);
        return new MessagingUnreadDto(counts.Count, counts.Values.Sum());
    }
}
