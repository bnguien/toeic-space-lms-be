using ToeicSpace.Classroom.Application.Common.Pagination;
using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;

public sealed class PostRepository(ClassroomDbContext db) : IPostRepository
{
    public Task<bool> ExistsClassAsync(Guid classId, CancellationToken ct) =>
        db.Classes.AnyAsync(x => x.Id == classId && x.Status != ClassStatus.Deleted, ct);

    public Task<ClassPost?> FindAsync(Guid classId, Guid id, CancellationToken ct) =>
        db.ClassPosts.SingleOrDefaultAsync(x => x.ClassId == classId && x.Id == id, ct);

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
        var query = db.ClassPosts.AsNoTracking().Where(x => x.ClassId == classId);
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
                x.Replies, x.Hearts, x.Mine, lookup[p.Id].ToArray());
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
        if (db.Database.IsMySql())
        {
            // The composite key arbitrates simultaneous retries. The upsert preserves CreatedAt.
            if (add)
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO ClassPostReactions (PostId, UserId, CreatedAt)
                    SELECT Id, {userId}, UTC_TIMESTAMP(6) FROM ClassPosts
                    WHERE Id = {postId} AND ClassId = {classId} AND DeletedAt IS NULL
                    ON DUPLICATE KEY UPDATE CreatedAt = ClassPostReactions.CreatedAt
                    """, ct);
            else
                await db.ClassPostReactions.Where(x => x.PostId == postId && x.UserId == userId).ExecuteDeleteAsync(ct);
        }
        else
        {
            var existing = await db.ClassPostReactions.FindAsync([postId, userId], ct);
            if (add && existing == null) db.Add(new ClassPostReaction { PostId = postId, UserId = userId });
            if (!add && existing != null) db.Remove(existing);
            await db.SaveChangesAsync(ct);
        }

        return await db.ClassPosts.Where(x => x.Id == postId && x.ClassId == classId)
            .Select(p => new PostHeartDto(p.Id, db.ClassPostReactions.Count(r => r.PostId == p.Id),
                db.ClassPostReactions.Any(r => r.PostId == p.Id && r.UserId == userId)))
            .SingleOrDefaultAsync(ct) ?? throw new ClassRuleException("post_not_found", "Post not found.", 404);
    }
}
