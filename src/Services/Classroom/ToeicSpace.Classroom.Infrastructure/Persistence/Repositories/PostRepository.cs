using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class PostRepository(ClassroomDbContext db) : IPostRepository
{
    // Filter before counting/paging and before every interaction, including signed downloads.
    internal static IQueryable<ClassPost> VisiblePosts(ClassroomDbContext db) => db.ClassPosts.Where(p =>
        p.PostType == "Discussion" || p.PostType == "Announcement" ||
        p.PostType == "Assignment" && db.ClassAssignments.Any(a => a.Id == p.ReferenceId &&
            a.ClassId == p.ClassId && a.Status == AssignmentStatus.Published) ||
        p.PostType == "Material" && db.ClassroomMaterials.Any(m => m.Id == p.ReferenceId &&
            m.ClassId == p.ClassId && m.Status == "Published") ||
        p.PostType == "Session" && p.SourceEventId != null && (
            p.SourceEventId.StartsWith("session:") && db.ClassSessions.Any(s => s.Id == p.ReferenceId && s.ClassId == p.ClassId) ||
            p.SourceEventId.StartsWith("schedule:") && db.ClassSchedules.Any(s => s.Id == p.ReferenceId && s.ClassId == p.ClassId) ||
            p.SourceEventId.StartsWith("meeting:") && db.InstantMeetings.Any(s => s.Id == p.ReferenceId && s.ClassId == p.ClassId) ||
            p.SourceEventId.StartsWith("room:") && p.ClassId == p.ReferenceId));

    public Task<bool> ExistsClassAsync(Guid classId, CancellationToken ct) =>
        db.Classes.AnyAsync(x => x.Id == classId && x.Status != ClassStatus.Deleted, ct);

    public Task<ClassPost?> FindAsync(Guid classId, Guid id, CancellationToken ct) =>
        VisiblePosts(db).SingleOrDefaultAsync(x => x.ClassId == classId && x.Id == id, ct);

    public Task<ClassPostReply?> ReplyAsync(Guid postId, Guid id, CancellationToken ct) =>
        db.ClassPostReplies.SingleOrDefaultAsync(x => x.PostId == postId && x.Id == id, ct);

    public Task<List<ClassPostAttachment>> FilesAsync(Guid postId, CancellationToken ct) =>
        db.ClassPostAttachments.Where(x => x.PostId == postId && x.Status == "Attached").ToListAsync(ct);

    public Task<List<ClassPostAttachment>> PendingAsync(Guid classId, Guid userId, Guid[] ids, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-1);
        return db.ClassPostAttachments.Where(x => x.ClassId == classId && x.UploadedBy == userId &&
            x.PostId == null && x.Status == "Ready" && x.CreatedAt > cutoff && ids.Contains(x.Id)).ToListAsync(ct);
    }

    public void Add(ClassPost post) => db.Add(post);
    public void Add(ClassPostReply reply) => db.Add(reply);
    public void Add(ClassPostAttachment file) => db.Add(file);

    private static DateTime Utc(DateTime date) => DateTime.SpecifyKind(date, DateTimeKind.Utc);

    public async Task<PagedResult<PostDto>> ReadAsync(Guid classId, Guid? postId, Guid userId,
        int page, int size, CancellationToken ct)
    {
        var query = VisiblePosts(db).AsNoTracking().Where(x => x.ClassId == classId);
        if (postId.HasValue) query = query.Where(x => x.Id == postId.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.IsPinned).ThenByDescending(x => x.PinnedAt)
            .ThenByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(p => new
            {
                Post = p,
                Teacher = db.Teachers.Where(t => t.TeacherId == p.AuthorId).Select(t => t.Name).FirstOrDefault(),
                Avatar = db.Teachers.Where(t => t.TeacherId == p.AuthorId).Select(t => t.AvatarUrl).FirstOrDefault(),
                Student = db.Students.Where(s => s.StudentId == p.AuthorId).Select(s => s.Name).FirstOrDefault(),
                Replies = db.ClassPostReplies.Count(r => r.PostId == p.Id),
                Hearts = db.ClassPostReactions.Count(r => r.PostId == p.Id),
                Mine = db.ClassPostReactions.Any(r => r.PostId == p.Id && r.UserId == userId)
            }).ToListAsync(ct);
        // Read only public source fields. Edits are visible without rewriting or republishing posts.
        var resources = new Dictionary<Guid, PostResourceDto>();
        var assignments = rows.Where(x => x.Post.PostType == "Assignment").Select(x => x.Post.ReferenceId!.Value).ToArray();
        var materials = rows.Where(x => x.Post.PostType == "Material").Select(x => x.Post.ReferenceId!.Value).ToArray();
        if (assignments.Length != 0)
        {
            var sources = await db.ClassAssignments.AsNoTracking().Where(a => a.ClassId == classId &&
                a.Status == AssignmentStatus.Published && assignments.Contains(a.Id))
                .Select(a => new { a.Id, a.Title, a.Kind, a.AvailableFrom, a.DueAt, a.CloseAt, a.UpdatedAt })
                .ToDictionaryAsync(a => a.Id, ct);
            foreach (var row in rows.Where(x => x.Post.PostType == "Assignment"))
            {
                if (!sources.TryGetValue(row.Post.ReferenceId!.Value, out var a)) throw ClassRuleException.NotFound();
                resources[row.Post.Id] = new(a.Kind.ToString(), AvailableFrom: Utc(a.AvailableFrom),
                    DueAt: a.DueAt.HasValue ? Utc(a.DueAt.Value) : null,
                    CloseAt: a.CloseAt.HasValue ? Utc(a.CloseAt.Value) : null);
                row.Post.Title = PostPublicationRules.Preview(a.Title, 200);
                row.Post.Content = $"{a.Kind} · Mở: {Utc(a.AvailableFrom):u}" +
                    (a.DueAt is {} due ? $" · Hạn: {Utc(due):u}" : "") +
                    (a.CloseAt is {} close ? $" · Đóng: {Utc(close):u}" : "");
                if (a.UpdatedAt > row.Post.UpdatedAt) row.Post.UpdatedAt = a.UpdatedAt;
            }
        }
        if (materials.Length != 0)
        {
            var sources = await db.ClassroomMaterials.AsNoTracking().Where(m => m.ClassId == classId &&
                m.Status == "Published" && materials.Contains(m.Id))
                .Select(m => new { m.Id, m.Title, m.Kind, m.ClassSessionId, m.ContentType, m.UpdatedAt })
                .ToDictionaryAsync(m => m.Id, ct);
            foreach (var row in rows.Where(x => x.Post.PostType == "Material"))
            {
                if (!sources.TryGetValue(row.Post.ReferenceId!.Value, out var m)) throw ClassRuleException.NotFound();
                resources[row.Post.Id] = new(m.Kind, m.ClassSessionId);
                row.Post.Title = PostPublicationRules.Preview(m.Title, 200);
                row.Post.Content = m.Kind == "Link" ? "Liên kết" : $"Tệp · {PostPublicationRules.Preview(m.ContentType)}";
                if (m.UpdatedAt > row.Post.UpdatedAt) row.Post.UpdatedAt = m.UpdatedAt;
            }
        }
        var ids = rows.Select(x => x.Post.Id).ToArray();
        var files = await db.ClassPostAttachments.AsNoTracking()
            .Where(x => x.ClassId == classId && x.Status == "Attached" && x.PostId.HasValue && ids.Contains(x.PostId.Value))
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync(ct);
        var lookup = files.ToLookup(x => x.PostId, x => new PostFileDto(x.Id, x.FileName, x.ContentType, x.SizeBytes));
        return new(rows.Select(x =>
        {
            var p = x.Post;
            return new PostDto(p.Id, p.ClassId, p.PostType, p.AuthorId,
                x.Teacher ?? x.Student ?? (p.AuthorId == null ? "System" : "Unknown"),
                x.Avatar, p.Title, p.Content, Utc(p.CreatedAt), Utc(p.UpdatedAt),
                p.IsPinned, p.PinnedAt is {} at ? Utc(at) : null, p.AllowReplies, p.ReferenceId,
                x.Replies, x.Hearts, x.Mine, lookup[p.Id].ToArray())
            {
                Resource = p.PostType == "Session" && p.SourceEventId is string key
                    ? new PostResourceDto(key.Split(':')[0], key.StartsWith("session:") ? p.ReferenceId : null)
                    : resources.GetValueOrDefault(p.Id)
            };
        }).ToArray(), page, size, total);
    }

    public async Task<PagedResult<PostReplyDto>> RepliesAsync(Guid postId, int page, int size, CancellationToken ct)
    {
        var query = db.ClassPostReplies.AsNoTracking().Where(r => r.PostId == postId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(r => new PostReplyDto(r.Id, r.PostId, r.AuthorId,
                db.Teachers.Where(t => t.TeacherId == r.AuthorId).Select(t => t.Name).FirstOrDefault()
                ?? db.Students.Where(s => s.StudentId == r.AuthorId).Select(s => s.Name).FirstOrDefault() ?? "Unknown",
                db.Teachers.Where(t => t.TeacherId == r.AuthorId).Select(t => t.AvatarUrl).FirstOrDefault(),
                r.Content, Utc(r.CreatedAt), Utc(r.UpdatedAt))).ToListAsync(ct);
        return new(items, page, size, total);
    }

    public async Task<PostHeartDto> SetHeartAsync(Guid classId, Guid postId, Guid userId, bool add, CancellationToken ct)
    {
        // A locking read serializes retries without relying on the connector's affected-row mode.
        await using var tx = db.Database.IsMySql() && db.Database.CurrentTransaction == null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct) : null;
        if (db.Database.IsMySql())
            await db.Database.SqlQuery<Guid>($"SELECT Id AS Value FROM ClassPosts WHERE Id = {postId} AND ClassId = {classId} FOR UPDATE").ToListAsync(ct);
        var visible = VisiblePosts(db).Where(x => x.Id == postId && x.ClassId == classId);
        if (!await visible.AnyAsync(ct)) throw new ClassRuleException("post_not_found", "Post not found.", 404);
        var existing = await db.ClassPostReactions.SingleOrDefaultAsync(x => x.PostId == postId && x.UserId == userId, ct);
        if (add != (existing != null))
        {
            if (add) db.Add(new ClassPostReaction { PostId = postId, UserId = userId });
            else db.Remove(existing!);
            await db.SaveChangesAsync(ct);
        }

        var result = await visible
            .Select(p => new PostHeartDto(p.Id, db.ClassPostReactions.Count(r => r.PostId == p.Id),
                db.ClassPostReactions.Any(r => r.PostId == p.Id && r.UserId == userId)))
            .SingleOrDefaultAsync(ct) ?? throw new ClassRuleException("post_not_found", "Post not found.", 404);

        if (tx != null) await tx.CommitAsync(ct);
        return result;
    }
}
