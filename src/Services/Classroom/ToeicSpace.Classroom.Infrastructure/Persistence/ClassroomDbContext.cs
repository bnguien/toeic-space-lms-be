using Microsoft.Extensions.Logging;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Infrastructure.Services.Posts;

namespace ToeicSpace.Classroom.Infrastructure.Persistence;

public sealed class ClassroomDbContext(DbContextOptions<ClassroomDbContext> options,
    IHostEnvironment? environment = null, IClassroomRealtime? realtime = null,
    ILogger<ClassroomDbContext>? logger = null) : DbContext(options)
{
    private readonly PostCommitInterceptor? delivery = realtime == null ? null : new(realtime, logger);

    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        if (delivery != null) builder.AddInterceptors(delivery);
    }

    public static bool PostsEnabled(IHostEnvironment? host) =>
        host != null && (host.IsDevelopment() || host.IsEnvironment("Testing") || PostsFlag());

    /// <summary>CLASSROOM_POSTS_ENABLED=true turns Posts on outside Development/Testing. Gateway and Notification read the same flag.</summary>
    public static bool PostsFlag() =>
        string.Equals(Environment.GetEnvironmentVariable("CLASSROOM_POSTS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase);

    internal bool PublishPosts { get; set; } = PostsEnabled(environment);

    public DbSet<Class> Classes => Set<Class>();
    public DbSet<ClassInstructor> ClassInstructors => Set<ClassInstructor>();
    public DbSet<TeacherReadModel> Teachers => Set<TeacherReadModel>();
    public DbSet<StudentReadModel> Students => Set<StudentReadModel>();
    public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
    public DbSet<Center> Centers => Set<Center>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<ClassRoomChange> ClassRoomChanges => Set<ClassRoomChange>();
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
    public DbSet<ClassScheduleAudit> ClassScheduleAudits => Set<ClassScheduleAudit>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<InstantMeeting> InstantMeetings => Set<InstantMeeting>();
    public DbSet<ClassroomMaterial> ClassroomMaterials => Set<ClassroomMaterial>();
    public DbSet<ClassSessionAudit> ClassSessionAudits => Set<ClassSessionAudit>();
    public DbSet<SchedulingResource> SchedulingResources => Set<SchedulingResource>();
    public DbSet<TeacherGoogleConnection> TeacherGoogleConnections => Set<TeacherGoogleConnection>();
    public DbSet<GoogleOAuthAttempt> GoogleOAuthAttempts => Set<GoogleOAuthAttempt>();
    public DbSet<SessionMeetProvisioning> SessionMeetProvisionings => Set<SessionMeetProvisioning>();
    public DbSet<GradebookPublication> GradebookPublications => Set<GradebookPublication>();
    public DbSet<GradebookReminder> GradebookReminders => Set<GradebookReminder>();
    public DbSet<ClassAssignment> ClassAssignments => Set<ClassAssignment>();
    public DbSet<AssignmentStudentResult> AssignmentStudentResults => Set<AssignmentStudentResult>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<ClassPost> ClassPosts => Set<ClassPost>();
    public DbSet<ClassPostReply> ClassPostReplies => Set<ClassPostReply>();
    public DbSet<ClassPostReaction> ClassPostReactions => Set<ClassPostReaction>();
    public DbSet<ClassPostAttachment> ClassPostAttachments => Set<ClassPostAttachment>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationParticipant> ConversationParticipants => Set<ConversationParticipant>();
    public DbSet<Message> Messages => Set<Message>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        LmsOutboxMessage.Configure(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClassroomDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    public bool SuppressActivityEvents { get; set; }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        if (SuppressActivityEvents)
            return await base.SaveChangesAsync(ct);

        var integrate = PublishPosts && ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            e.Entity is ClassAssignment or ClassroomMaterial or ClassSchedule or ClassSession or InstantMeeting or ClassPost or ClassPostReply or ClassPostReaction or Class);
        await using var transaction = integrate && Database.IsRelational() && Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(ct) : null;
        var generated = new List<ClassPost>();
        var events = new List<LmsActivityIntegrationEvent>();
        try
        {
            var posts = integrate ? new PostActivityStager(this) : null;
            var propagated = posts?.PropagatedSessions() ?? [];
            if (posts != null) await posts.StageAsync(propagated, generated, events, ct);
            events.AddRange(await new LmsActivityCapture(this).CaptureAsync(propagated, generated, events, ct));
            foreach (var message in events) LmsOutboxMessage.Add(this, message);
            var changes = posts != null && delivery != null ? await posts.ChangesAsync(ct) : null;
            var written = await base.SaveChangesAsync(ct);
            if (changes is { Count: > 0 })
                await delivery!.SavedAsync(Database.CurrentTransaction?.TransactionId, changes);
            if (transaction != null) await transaction.CommitAsync(ct);
            return written;
        }
        catch
        {
            foreach (var post in generated) Entry(post).State = EntityState.Detached;
            var ids = events.Select(x => x.Id).ToHashSet();
            foreach (var pending in ChangeTracker.Entries<LmsOutboxMessage>().Where(x => ids.Contains(x.Entity.Id)).ToArray())
                pending.State = EntityState.Detached;
            throw;
        }
    }
}
