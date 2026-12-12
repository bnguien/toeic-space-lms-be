using ToeicSpace.Classroom.Application.DTOs.Posts;
using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using static ToeicSpace.Classroom.Application.Services.PostPublicationRules;

namespace ToeicSpace.Classroom.Infrastructure.Services.Posts;

internal sealed class PostActivityStager(ClassroomDbContext db)
{
    internal HashSet<Guid> PropagatedSessions()
    {
        var rooms = db.ChangeTracker.Entries<Class>().Where(e => e.State == EntityState.Modified &&
            e.Property(x => x.DefaultRoomId).OriginalValue != e.Entity.DefaultRoomId).Select(e => e.Entity.Id).ToHashSet();
        var covered = db.ChangeTracker.Entries<ClassSession>().Where(e => rooms.Contains(e.Entity.ClassId))
            .Select(e => e.Entity.Id).ToHashSet();
        return db.ChangeTracker.Entries<ClassSessionAudit>()
            .Where(x => x.State == EntityState.Added && IsPropagated(x.Entity.Action, covered.Contains(x.Entity.ClassSessionId)))
            .Select(x => x.Entity.ClassSessionId).ToHashSet();
    }

    private IEnumerable<ClassPost> PublicationCandidates(IReadOnlySet<Guid> propagated)
    {
        var sessionActors = db.ChangeTracker.Entries<ClassSessionAudit>().Where(e => e.State == EntityState.Added)
            .ToLookup(e => e.Entity.ClassSessionId, e => e.Entity.ActorId);
        var scheduleActors = db.ChangeTracker.Entries<ClassScheduleAudit>().Where(e => e.State == EntityState.Added)
            .ToLookup(e => e.Entity.ClassScheduleId, e => e.Entity.ActorId);
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            var added = entry.State == EntityState.Added;
            bool Changed(string name) => !added && entry.Property(name).IsModified &&
                !Equals(entry.Property(name).OriginalValue, entry.Property(name).CurrentValue);
            var post = entry.Entity switch
            {
                ClassAssignment a => Assignment(a, added || Changed(nameof(a.Status))),
                ClassroomMaterial m => Material(m, added || Changed(nameof(m.Status))),
                Class c when Changed(nameof(c.DefaultRoomId)) => DefaultRoom(c),
                ClassSchedule schedule => Schedule(schedule, added ? null : (ClassSchedule)entry.OriginalValues.ToObject(),
                    scheduleActors[schedule.Id].FirstOrDefault()),
                ClassSession session when !propagated.Contains(session.Id) =>
                    Session(session, added ? null : (ClassSession)entry.OriginalValues.ToObject(),
                        sessionActors[session.Id].FirstOrDefault()),
                InstantMeeting room => Meeting(room, added, Changed(nameof(room.MeetingUrl)), Changed(nameof(room.EndedAt))),
                _ => null
            };
            if (post != null) yield return post;
        }
    }

    internal async Task StageAsync(IReadOnlySet<Guid> propagated, List<ClassPost> generated,
        List<LmsActivityIntegrationEvent> events, CancellationToken ct)
    {
        // Serialize competing publications before the first consistent read, including moderated posts.
        if (db.Database.IsMySql())
        {
            foreach (var e in db.ChangeTracker.Entries<ClassroomMaterial>().Where(e => e.State == EntityState.Modified &&
                         e.Entity.Status == "Published" && e.Property(x => x.Status).IsModified).OrderBy(e => e.Entity.Id))
                await db.Database.SqlQuery<Guid>($"SELECT Id AS Value FROM ClassroomMaterials WHERE Id = {e.Entity.Id} FOR UPDATE").ToListAsync(ct);
            foreach (var e in db.ChangeTracker.Entries<ClassAssignment>().Where(e => e.State == EntityState.Modified &&
                         e.Entity.Status == AssignmentStatus.Published && e.Property(x => x.Status).IsModified).OrderBy(e => e.Entity.Id))
                await db.Database.SqlQuery<Guid>($"SELECT Id AS Value FROM ClassAssignments WHERE Id = {e.Entity.Id} FOR UPDATE").ToListAsync(ct);
        }
        var candidates = PublicationCandidates(propagated).ToArray();
        var closing = candidates.Where(x => x.SourceEventId!.EndsWith(":closed")).Select(x => x.ClassId).ToArray();
        if (closing.Length > 0)
        {
            var deleted = await db.Classes.Where(x => closing.Contains(x.Id) && x.Status == ClassStatus.Deleted)
                .Select(x => x.Id).ToListAsync(ct);
            candidates = candidates.Where(x => !deleted.Contains(x.ClassId) || !x.SourceEventId!.EndsWith(":closed")).ToArray();
        }
        if (candidates.Length > 0)
        {
            // A moderated post is a tombstone. Republishing must never bypass moderation.
            var keys = candidates.Select(p => p.SourceEventId!).Distinct().ToArray();
            var existing = await db.ClassPosts.IgnoreQueryFilters().Where(p => keys.Contains(p.SourceEventId!))
                .Select(p => new { p.ClassId, p.SourceEventId }).ToListAsync(ct);
            var seen = existing.Select(p => (p.ClassId, p.SourceEventId)).ToHashSet();
            foreach (var candidate in candidates)
                if (seen.Add((candidate.ClassId, candidate.SourceEventId))) generated.Add(candidate);
            db.ClassPosts.AddRange(generated);
        }

        var created = db.ChangeTracker.Entries<ClassPost>().Where(x => x.State == EntityState.Added)
            .Select(x => x.Entity).ToArray();
        var replies = db.ChangeTracker.Entries<ClassPostReply>().Where(x => x.State == EntityState.Added)
            .Select(x => x.Entity).ToArray();
        if (created.Length == 0 && replies.Length == 0) return;

        var parents = new Dictionary<Guid, ClassPost>();
        if (replies.Length != 0)
        {
            var ids = replies.Select(x => x.PostId).Distinct().ToArray();
            parents = await PostRepository.VisiblePosts(db).AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            if (parents.Count != ids.Length) throw new ClassRuleException("post_not_found", "Post not found.", 404);
        }
        var all = created.Concat(parents.Values).ToArray();
        var classIds = all.Select(p => p.ClassId).Distinct().ToArray();
        var names = await db.Classes.AsNoTracking().Where(c => classIds.Contains(c.Id) && c.Status != ClassStatus.Deleted)
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        foreach (var entry in db.ChangeTracker.Entries<Class>().Where(x => classIds.Contains(x.Entity.Id)))
        {
            if (entry.State == EntityState.Deleted || entry.Entity.Status == ClassStatus.Deleted)
                throw ClassRuleException.NotFound();
            if (entry.State is EntityState.Added or EntityState.Modified) names[entry.Entity.Id] = entry.Entity.Name;
        }
        if (names.Count != classIds.Length) throw ClassRuleException.NotFound();

        var memberships = await db.ClassEnrollments.AsNoTracking().Where(x => classIds.Contains(x.ClassId) &&
            x.StudentId != Guid.Empty && x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null)
            .Select(x => new { x.Id, x.ClassId, x.StudentId }).ToDictionaryAsync(x => x.Id, x => (x.ClassId, x.StudentId), ct);
        foreach (var entry in db.ChangeTracker.Entries<ClassEnrollment>().Where(x => x.State != EntityState.Unchanged))
        {
            var e = entry.Entity;
            memberships.Remove(e.Id);
            if (entry.State != EntityState.Deleted && e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null &&
                e.StudentId != Guid.Empty) memberships[e.Id] = (e.ClassId, e.StudentId);
        }
        var audience = memberships.Values.ToLookup(x => x.ClassId, x => x.StudentId);
        var authorIds = all.Where(x => x.AuthorId.HasValue).Select(x => x.AuthorId!.Value).Distinct().ToArray();
        // Identity publishes all roles into the local projections, including role and status changes.
        var authors = await db.Teachers.AsNoTracking().Where(x => authorIds.Contains(x.TeacherId))
            .Select(x => new { x.TeacherId, x.Name, x.Role, x.Status }).ToDictionaryAsync(x => x.TeacherId, ct);

        ClassroomPostActivity Metadata(ClassPost p) => new(p.ClassId, Preview(names[p.ClassId]), p.Id, p.PostType,
            p.AuthorId, Preview(authors.GetValueOrDefault(p.AuthorId ?? Guid.Empty)?.Name, 60),
            Preview(p.Title), p.ReferenceId, p.SourceEventId?.Split(':')[0]);

        foreach (var group in created.GroupBy(p => p.ClassId))
        {
            var recipients = audience[group.Key].Distinct().ToArray();
            if (recipients.Length == 0) continue;
            foreach (var p in group)
                events.Add(new(LmsActivity.ClassPostCreated, recipients, p.Id, Preview(p.Content))
                {
                    Id = p.Id, OccurredOn = p.CreatedAt, Post = Metadata(p)
                });
        }
        if (replies.Length == 0) return;
        var staff = await db.ClassInstructors.AsNoTracking().Where(x => classIds.Contains(x.ClassId) &&
            x.UnassignedAt == null && authorIds.Contains(x.TeacherId))
            .Select(x => new { x.ClassId, x.TeacherId }).ToListAsync(ct);
        foreach (var reply in replies)
        {
            var p = parents[reply.PostId];
            if (p.AuthorId is not Guid author) continue;
            var profile = authors.GetValueOrDefault(author);
            var role = PostNotificationRules.ReplyRecipientRole(author, reply.AuthorId, profile?.Role,
                profile == null || profile.Status == "Active",
                staff.Any(x => x.ClassId == p.ClassId && x.TeacherId == author), audience[p.ClassId].Contains(author));
            if (role == null) continue;
            events.Add(new(LmsActivity.ClassPostReplyCreated, [author], p.Id, Preview(reply.Content))
            {
                Id = reply.Id, OccurredOn = reply.CreatedAt,
                Post = Metadata(p) with { ReplyId = reply.Id, ReplyAuthorId = reply.AuthorId, RecipientRole = role }
            });
        }
    }

    internal async Task<List<(PostChangeKind Kind, PostChange Change)>> ChangesAsync(CancellationToken ct)
    {
        var changes = new List<(PostChangeKind, PostChange)>();
        void Add(PostChangeKind kind, Guid classroom, Guid post, Guid? reply = null)
        {
            var id = kind == PostChangeKind.PostCreated ? post :
                kind == PostChangeKind.PostReplyCreated ? reply!.Value : Guid.NewGuid();
            changes.Add((kind, new(id, classroom, post, reply, DateTime.UtcNow)));
        }

        var parents = new HashSet<Guid>();
        var sources = new Dictionary<(Guid ClassId, Guid Id, string Type), PostChangeKind>();
        foreach (var e in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged))
        {
            bool Changed(string field) => e.State == EntityState.Modified && e.Property(field).IsModified &&
                !Equals(e.Property(field).OriginalValue, e.Property(field).CurrentValue);
            switch (e.Entity)
            {
                case ClassPost post:
                    if (e.State == EntityState.Added) Add(PostChangeKind.PostCreated, post.ClassId, post.Id);
                    else if (e.State == EntityState.Deleted || Changed(nameof(post.DeletedAt)))
                        Add(PostChangeKind.PostDeleted, post.ClassId, post.Id);
                    else
                    {
                        if (Changed(nameof(post.IsPinned))) Add(PostChangeKind.PostPinnedChanged, post.ClassId, post.Id);
                        if (Changed(nameof(post.AllowReplies))) Add(PostChangeKind.PostReplyPermissionChanged, post.ClassId, post.Id);
                        if (Changed(nameof(post.Title)) || Changed(nameof(post.Content)))
                            Add(PostChangeKind.PostUpdated, post.ClassId, post.Id);
                    }
                    break;
                case ClassPostReply reply: parents.Add(reply.PostId); break;
                case ClassPostReaction heart: parents.Add(heart.PostId); break;
                case ClassPostAttachment { PostId: Guid id, Status: "Removed" }: parents.Add(id); break;
                case ClassAssignment a when e.State != EntityState.Added:
                    sources[(a.ClassId, a.Id, "Assignment")] = e.State == EntityState.Deleted || Changed(nameof(a.Status))
                        ? PostChangeKind.PostVisibilityChanged : PostChangeKind.PostUpdated;
                    break;
                case ClassroomMaterial m when e.State != EntityState.Added:
                    sources[(m.ClassId, m.Id, "Material")] = e.State == EntityState.Deleted || Changed(nameof(m.Status))
                        ? PostChangeKind.PostVisibilityChanged : PostChangeKind.PostUpdated;
                    break;
            }
        }
        if (sources.Count > 0)
        {
            var ids = sources.Keys.Select(x => x.Id).ToArray();
            var links = await db.ClassPosts.AsNoTracking().Where(x => x.ReferenceId.HasValue && ids.Contains(x.ReferenceId.Value))
                .Select(x => new { x.Id, x.ClassId, x.ReferenceId, x.PostType }).ToListAsync(ct);
            foreach (var link in links)
                if (sources.TryGetValue((link.ClassId, link.ReferenceId!.Value, link.PostType), out var kind))
                    Add(kind, link.ClassId, link.Id);
        }
        if (parents.Count == 0) return changes;
        var classes = await PostRepository.VisiblePosts(db).AsNoTracking().Where(x => parents.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.ClassId, ct);
        foreach (var e in db.ChangeTracker.Entries<ClassPostReply>().Where(e => e.State != EntityState.Unchanged))
        {
            var reply = e.Entity;
            if (!classes.TryGetValue(reply.PostId, out var classroom)) throw PostMissing();
            if (e.State == EntityState.Modified && e.Property(x => x.Content).OriginalValue == reply.Content &&
                e.Property(x => x.DeletedAt).OriginalValue == reply.DeletedAt) continue;
            Add(e.State == EntityState.Added ? PostChangeKind.PostReplyCreated :
                e.State == EntityState.Deleted || reply.DeletedAt != null ? PostChangeKind.PostReplyDeleted :
                PostChangeKind.PostReplyUpdated, classroom, reply.PostId, reply.Id);
        }
        foreach (var e in db.ChangeTracker.Entries<ClassPostReaction>().Where(e => e.State is EntityState.Added or EntityState.Deleted))
        {
            if (!classes.TryGetValue(e.Entity.PostId, out var classroom)) throw PostMissing();
            Add(PostChangeKind.PostHeartChanged, classroom, e.Entity.PostId);
        }
        foreach (var e in db.ChangeTracker.Entries<ClassPostAttachment>().Where(e => e.State == EntityState.Modified &&
                     e.Entity.Status == "Removed" && e.Property(x => x.Status).OriginalValue == "Attached"))
            if (e.Entity.PostId is Guid id && classes.TryGetValue(id, out var classroom) &&
                !changes.Any(x => x.Item2.PostId == id)) Add(PostChangeKind.PostUpdated, classroom, id);
        return changes;

        static ClassRuleException PostMissing() => new("post_not_found", "Post not found.", 404);
    }
}
