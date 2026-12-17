using MediatR;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.MarkConversationRead;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversation;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversationMessages;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetConversations;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingContacts;
using ToeicSpace.Classroom.Application.Features.Messaging.Queries.GetMessagingUnread;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class MessagingTests : IDisposable
{
    private readonly string database = Guid.NewGuid().ToString();
    private readonly ClassroomDbContext db;
    private readonly ClassroomActor teacher = new(Guid.NewGuid(), false, true, false);
    private readonly ClassroomActor student = new(Guid.NewGuid(), false, false, true);
    // Student of class B only, taught by another teacher.
    private readonly ClassroomActor outsider = new(Guid.NewGuid(), false, false, true);
    private readonly ClassroomActor otherTeacher = new(Guid.NewGuid(), false, true, false);
    private readonly ClassroomActor admin = new(Guid.NewGuid(), true, false, false);
    private readonly Class classA = new() { Code = "A", Name = "TOEIC 650+", Status = ClassStatus.Active };
    private readonly Class classB = new() { Code = "B", Name = "TOEIC 450+", Status = ClassStatus.Active };
    private readonly ClassEnrollment enrollment;
    private readonly ClassInstructor instructor;
    private readonly FakeMessagingRealtime realtime = new();
    private readonly ServiceProvider services;
    private readonly ISender sender;

    public MessagingTests()
    {
        db = Context();
        enrollment = new ClassEnrollment { ClassId = classA.Id, StudentId = student.UserId, Status = EnrollmentStatus.Active };
        instructor = new ClassInstructor { ClassId = classA.Id, TeacherId = teacher.UserId };
        db.Classes.AddRange(classA, classB);
        db.ClassInstructors.AddRange(instructor, new ClassInstructor { ClassId = classB.Id, TeacherId = otherTeacher.UserId });
        db.ClassEnrollments.AddRange(enrollment,
            new ClassEnrollment { ClassId = classB.Id, StudentId = outsider.UserId, Status = EnrollmentStatus.Active });
        db.Teachers.AddRange(new TeacherReadModel { TeacherId = teacher.UserId, Name = "Cô Lan", AvatarUrl = "lan.png" },
            new TeacherReadModel { TeacherId = otherTeacher.UserId, Name = "Thầy Minh" });
        db.Students.AddRange(new StudentReadModel { StudentId = student.UserId, Name = "Học viên An" },
            new StudentReadModel { StudentId = outsider.UserId, Name = "Học viên Bình" });
        db.SaveChanges();
        services = new ServiceCollection().AddLogging().AddApplicationServices()
            .AddSingleton<IUnitOfWork>(new UnitOfWork(db))
            .AddSingleton<IMessagingRepository>(TestCipher.Repository(db))
            .AddSingleton<IMessagingRealtime>(realtime).BuildServiceProvider();
        sender = services.GetRequiredService<ISender>();
    }

    private ClassroomDbContext Context() =>
        new(new DbContextOptionsBuilder<ClassroomDbContext>().UseInMemoryDatabase(database).Options);

    public void Dispose() { services.Dispose(); db.Dispose(); }

    private Task<ConversationDto> Start(ClassroomActor actor, Guid userId) =>
        sender.Send(new StartConversationCommand(actor, userId));

    private Task<MessageDto> Send(ClassroomActor actor, Guid conversationId, string text) =>
        sender.Send(new SendMessageCommand(actor, conversationId, text));

    private async Task<ClassRuleException> Reject<T>(IRequest<T> request, int status, string? code = null)
    {
        var error = await Assert.ThrowsAsync<ClassRuleException>(() => sender.Send(request));
        Assert.Equal(status, error.StatusCode);
        if (code != null) Assert.Equal(code, error.Code);
        return error;
    }

    [Fact]
    public async Task Teacher_and_enrolled_student_share_one_conversation()
    {
        var opened = await Start(teacher, student.UserId);
        Assert.Equal((student.UserId, "Học viên An", "Student"), (opened.Counterpart.Id, opened.Counterpart.Name, opened.Counterpart.Role));
        Assert.True(opened.CanSend);
        Assert.Null(opened.LastMessage);

        // Get-or-create from either side returns the same conversation.
        Assert.Equal(opened.Id, (await Start(teacher, student.UserId)).Id);
        var fromStudent = await Start(student, teacher.UserId);
        Assert.Equal(opened.Id, fromStudent.Id);
        Assert.Equal(("Cô Lan", "lan.png", "Teacher"),
            (fromStudent.Counterpart.Name, fromStudent.Counterpart.AvatarUrl, fromStudent.Counterpart.Role));

        await Send(teacher, opened.Id, "Chào em");
        var reply = await Send(student, opened.Id, "  Em chào cô  ");
        Assert.Equal(("Em chào cô", 2L, student.UserId), (reply.Content, reply.Sequence, reply.SenderId));
        Assert.Single(await db.Conversations.ToListAsync());
    }

    [Fact]
    public async Task Pairs_outside_a_shared_class_are_forbidden()
    {
        await Reject(new StartConversationCommand(teacher, outsider.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(outsider, teacher.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(student, outsider.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(teacher, otherTeacher.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(teacher, teacher.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(admin, student.UserId), 403, "forbidden_message");
        await Reject(new StartConversationCommand(teacher, Guid.NewGuid()), 403, "forbidden_message");
        await Reject(new StartConversationCommand(teacher, Guid.Empty), 400, "validation_error");
        Assert.Empty(await db.Conversations.ToListAsync());
    }

    [Theory]
    [InlineData("withdrawn")]
    [InlineData("unassigned")]
    [InlineData("deleted")]
    public async Task Ended_relationship_blocks_sending_but_keeps_history(string change)
    {
        var conversation = await Start(teacher, student.UserId);
        await Send(teacher, conversation.Id, "Before");
        if (change == "withdrawn") enrollment.WithdrawnAt = DateTime.UtcNow;
        else if (change == "unassigned") instructor.UnassignedAt = DateTime.UtcNow;
        else classA.Status = ClassStatus.Deleted;
        await db.SaveChangesAsync();

        await Reject(new SendMessageCommand(student, conversation.Id, "After"), 403, "forbidden_message");
        await Reject(new SendMessageCommand(teacher, conversation.Id, "After"), 403, "forbidden_message");
        await Reject(new StartConversationCommand(teacher, student.UserId), 403, "forbidden_message");
        var page = await sender.Send(new GetConversationMessagesQuery(student, conversation.Id, null, 30));
        Assert.Equal("Before", Assert.Single(page.Items).Content);
        Assert.False(Assert.Single(await sender.Send(new GetConversationsQuery(student))).CanSend);
    }

    [Fact]
    public async Task Only_participants_reach_a_conversation()
    {
        var conversation = await Start(teacher, student.UserId);
        await Send(teacher, conversation.Id, "private");
        // The strangers have a conversation of their own: a real id they own must not open someone else's.
        var theirs = await Start(outsider, otherTeacher.UserId);
        realtime.Published.Clear();
        // IDOR on every conversation-scoped endpoint: someone else's id and an id that does not exist look the same.
        foreach (var id in new[] { conversation.Id, Guid.NewGuid() })
        foreach (var stranger in new[] { outsider, otherTeacher, admin })
        {
            var (status, code) = stranger == admin ? (403, "forbidden_message") : (404, "conversation_not_found");
            await Reject(new GetConversationQuery(stranger, id), status, code);
            await Reject(new GetConversationMessagesQuery(stranger, id, null, 30), status, code);
            await Reject(new SendMessageCommand(stranger, id, "hi"), status, code);
            await Reject(new MarkConversationReadCommand(stranger, id), status, code);
        }
        // Nothing leaked or changed: no new message, no read receipt, no push.
        Assert.Single(await db.Messages.Where(x => x.ConversationId == conversation.Id).ToListAsync());
        Assert.All(await db.ConversationParticipants.AsNoTracking().Where(x => x.ConversationId == conversation.Id && x.UserId != teacher.UserId)
            .ToListAsync(), x => Assert.Null(x.LastReadAt));
        Assert.Empty(realtime.Published);
        Assert.Equal([theirs.Id], (await sender.Send(new GetConversationsQuery(outsider))).Select(x => x.Id));
        await Reject(new GetConversationsQuery(admin), 403, "forbidden_message");
        // Starting a conversation with someone outside one's classes is refused, never an existing conversation id.
        await Reject(new StartConversationCommand(outsider, teacher.UserId), 403, "forbidden_message");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    [InlineData(null)]
    [InlineData("bad\u0007bell")]
    public async Task Empty_or_invalid_messages_are_rejected(string? content)
    {
        var conversation = await Start(teacher, student.UserId);
        await Reject(new SendMessageCommand(teacher, conversation.Id, content), 400, "validation_error");
        Assert.Empty(await db.Messages.ToListAsync());
        Assert.Empty(realtime.Published);
    }

    [Fact]
    public async Task Messages_are_trimmed_and_limited_to_2000_characters()
    {
        var conversation = await Start(teacher, student.UserId);
        var error = await Reject(new SendMessageCommand(teacher, conversation.Id, new string('a', 2001)), 400, "validation_error");
        Assert.Contains("Content", error.Errors!.Keys);
        var longest = await Send(teacher, conversation.Id, "  " + new string('a', 2000) + "\n");
        Assert.Equal(2000, longest.Content.Length);
        var multiline = await Send(teacher, conversation.Id, "Dòng 1\nDòng 2 <3");
        Assert.Equal("Dòng 1\nDòng 2 <3", multiline.Content);
    }

    [Fact]
    public async Task Message_pages_use_a_sequence_cursor_newest_last()
    {
        var conversation = await Start(teacher, student.UserId);
        for (var i = 1; i <= 7; i++) await Send(i % 2 == 0 ? student : teacher, conversation.Id, $"m{i}");

        var newest = await sender.Send(new GetConversationMessagesQuery(student, conversation.Id, null, 3));
        Assert.Equal(["m5", "m6", "m7"], newest.Items.Select(x => x.Content));
        Assert.True(newest.HasMore);
        Assert.Equal(5, newest.NextBefore);

        var older = await sender.Send(new GetConversationMessagesQuery(student, conversation.Id, newest.NextBefore, 3));
        Assert.Equal(["m2", "m3", "m4"], older.Items.Select(x => x.Content));
        Assert.Equal(2, older.NextBefore);

        var oldest = await sender.Send(new GetConversationMessagesQuery(student, conversation.Id, older.NextBefore, 3));
        Assert.Equal(["m1"], oldest.Items.Select(x => x.Content));
        Assert.False(oldest.HasMore);
        Assert.Null(oldest.NextBefore);

        await Reject(new GetConversationMessagesQuery(student, conversation.Id, null, 0), 400, "validation_error");
        await Reject(new GetConversationMessagesQuery(student, conversation.Id, null, 101), 400, "validation_error");
        await Reject(new GetConversationMessagesQuery(student, conversation.Id, 0, 30), 400, "validation_error");
    }

    [Fact]
    public async Task Unread_counts_follow_last_read_and_publish_read_receipts()
    {
        var conversation = await Start(teacher, student.UserId);
        for (var i = 0; i < 3; i++) await Send(teacher, conversation.Id, $"t{i}");

        var inbox = Assert.Single(await sender.Send(new GetConversationsQuery(student)));
        Assert.Equal((3, "t2"), (inbox.UnreadCount, inbox.LastMessage!.Content));
        Assert.Equal(new MessagingUnreadDto(1, 3), await sender.Send(new GetMessagingUnreadQuery(student)));
        // Own messages are never unread.
        Assert.Equal(0, Assert.Single(await sender.Send(new GetConversationsQuery(teacher))).UnreadCount);
        Assert.Equal(new MessagingUnreadDto(0, 0), await sender.Send(new GetMessagingUnreadQuery(teacher)));

        realtime.Published.Clear();
        await sender.Send(new MarkConversationReadCommand(student, conversation.Id));
        var receipt = Assert.Single(realtime.Published);
        Assert.Equal(MessagingChangeKind.ConversationRead, receipt.Kind);
        Assert.Equal(student.UserId, receipt.Change.ActorId);
        Assert.Equivalent(new[] { teacher.UserId, student.UserId }, receipt.Recipients);
        Assert.Equal(0, Assert.Single(await sender.Send(new GetConversationsQuery(student))).UnreadCount);
        var teacherView = Assert.Single(await sender.Send(new GetConversationsQuery(teacher)));
        Assert.Equal(receipt.Change.OccurredAt, teacherView.CounterpartLastReadAt);
        Assert.Equal(teacherView.CounterpartLastReadAt,
            (await sender.Send(new GetConversationMessagesQuery(teacher, conversation.Id, null, 30))).CounterpartLastReadAt);

        // Marking again is a no-op without a receipt.
        await sender.Send(new MarkConversationReadCommand(student, conversation.Id));
        Assert.Single(realtime.Published);

        await Send(teacher, conversation.Id, "t3");
        Assert.Equal(new MessagingUnreadDto(1, 1), await sender.Send(new GetMessagingUnreadQuery(student)));
    }

    [Fact]
    public async Task New_messages_are_pushed_to_both_participants_only()
    {
        var conversation = await Start(student, teacher.UserId);
        var message = await Send(student, conversation.Id, "Cô ơi");
        var pushed = Assert.Single(realtime.Published);
        Assert.Equal(MessagingChangeKind.MessageCreated, pushed.Kind);
        Assert.Equal((message.Id, conversation.Id, student.UserId), (pushed.Change.EventId, pushed.Change.ConversationId, pushed.Change.ActorId));
        Assert.Equal(message, pushed.Change.Message);
        Assert.Equivalent(new[] { teacher.UserId, student.UserId }, pushed.Recipients);
    }

    [Fact]
    public async Task Conversation_list_is_ordered_by_activity_and_hides_empty_ones_from_the_recipient()
    {
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classA.Id, StudentId = outsider.UserId, Status = EnrollmentStatus.Active });
        await db.SaveChangesAsync();
        var first = await Start(teacher, student.UserId);
        var second = await Start(teacher, outsider.UserId);
        Assert.Empty(await sender.Send(new GetConversationsQuery(student)));
        Assert.Equal(2, (await sender.Send(new GetConversationsQuery(teacher))).Count);

        // The recipient can still open the empty conversation directly (deep link), and strangers cannot.
        var direct = await sender.Send(new GetConversationQuery(student, first.Id));
        Assert.Equal((teacher.UserId, true, 0), (direct.Counterpart.Id, direct.CanSend, direct.UnreadCount));
        await Reject(new GetConversationQuery(student, second.Id), 404, "conversation_not_found");

        await Send(teacher, second.Id, "second");
        await Send(teacher, first.Id, "first");
        var list = await sender.Send(new GetConversationsQuery(teacher));
        Assert.Equal([first.Id, second.Id], list.Select(x => x.Id));
        Assert.Equal(first.Id, Assert.Single(await sender.Send(new GetConversationsQuery(student))).Id);
    }

    [Fact]
    public async Task Contacts_list_only_people_of_shared_classes()
    {
        var conversation = await Start(teacher, student.UserId);
        var contacts = await sender.Send(new GetMessagingContactsQuery(teacher));
        var contact = Assert.Single(contacts);
        Assert.Equal((student.UserId, "Student", conversation.Id), (contact.Id, contact.Role, contact.ConversationId));
        Assert.Equal(["TOEIC 650+"], contact.Classes);

        var teachers = await sender.Send(new GetMessagingContactsQuery(student));
        Assert.Equal((teacher.UserId, "Teacher", "lan.png"), (teachers[0].Id, teachers[0].Role, teachers[0].AvatarUrl));
        Assert.Equal(otherTeacher.UserId, Assert.Single(await sender.Send(new GetMessagingContactsQuery(outsider))).Id);
        await Reject(new GetMessagingContactsQuery(admin), 403, "forbidden_message");

        enrollment.WithdrawnAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        Assert.Empty(await sender.Send(new GetMessagingContactsQuery(student)));
    }

    [Fact]
    public void Messaging_routes_stay_outside_the_posts_preview_gate()
    {
        var collection = new ServiceCollection().AddLogging();
        // PostPreviewConvention is what Production applies; messaging must survive it.
        collection.AddControllers(options => options.Conventions.Add(new PostPreviewConvention()))
            .AddApplicationPart(typeof(MessagingController).Assembly);
        using var provider = collection.BuildServiceProvider();
        var routes = provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Where(x => x.RouteValues["controller"] == "Messaging").ToList();
        Assert.Equal(8, routes.Count);
        Assert.All(routes, r =>
        {
            var template = r.AttributeRouteInfo!.Template!;
            Assert.StartsWith("api/v1/messaging/", template);
            // The Gateway hides /classroom/api/v1/classes/{id}/posts* and any "internal" segment outside Development.
            Assert.DoesNotContain("/posts", template);
            Assert.DoesNotContain("internal", template, StringComparison.OrdinalIgnoreCase);
        });
    }

    private sealed class FakeMessagingRealtime : IMessagingRealtime
    {
        public List<(MessagingChangeKind Kind, MessagingChange Change, IReadOnlyCollection<Guid> Recipients)> Published { get; } = [];

        public Task PublishAsync(MessagingChangeKind kind, MessagingChange change, IReadOnlyCollection<Guid> recipients)
        {
            Published.Add((kind, change, recipients));
            return Task.CompletedTask;
        }
    }
}

// Relational (SQLite file): InMemory has no transactions, so a failed save there would still keep the message.
public sealed class MessagingSequenceTests : IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"classroom-msg-{Guid.NewGuid():N}.db");
    private readonly Conversation conversation;
    private readonly Guid teacher = Guid.NewGuid();
    private readonly Guid student = Guid.NewGuid();

    public MessagingSequenceTests()
    {
        using var db = Open();
        // The model has one MySQL IF() computed column (InstantMeeting); SQLite spells it IIF().
        db.Database.ExecuteSqlRaw(db.Database.GenerateCreateScript().Replace("IF(`", "IIF(`"));
        conversation = new Conversation { PairKey = Conversation.KeyFor(teacher, student), CreatedBy = teacher };
        conversation.Participants.Add(new ConversationParticipant { ConversationId = conversation.Id, UserId = teacher, Role = "Teacher" });
        conversation.Participants.Add(new ConversationParticipant { ConversationId = conversation.Id, UserId = student, Role = "Student" });
        db.Add(conversation);
        db.SaveChanges();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(file);
    }

    private ClassroomDbContext Open() =>
        new(new DbContextOptionsBuilder<ClassroomDbContext>().UseSqlite($"Data Source={file}").Options);

    [Fact]
    public async Task Racing_senders_get_consecutive_sequence_numbers()
    {
        // Context A has read the conversation; context B appends first, so A's first save hits the concurrency token
        // and is rolled back before A retries with a fresh read.
        await using var a = Open();
        await using var b = Open();
        var repositoryA = TestCipher.Repository(a);
        Assert.NotNull(await repositoryA.FindForParticipantAsync(conversation.Id, teacher, default));
        var first = await TestCipher.Repository(b).AppendAsync(conversation.Id, student, "first", default);
        var second = await repositoryA.AppendAsync(conversation.Id, teacher, "second", default);
        Assert.Equal((1L, 2L), (first.Sequence, second.Sequence));
        Assert.True(second.CreatedAt > first.CreatedAt);
        await using var check = Open();
        var stored = await TestCipher.Repository(check).MessagesAsync(conversation.Id, teacher, null, 10, default);
        Assert.Equal(["first", "second"], stored.Items.Select(x => x.Content));
        Assert.Equal(2, (await check.Conversations.SingleAsync()).LastSequence);
    }

    [Fact]
    public async Task Get_or_create_is_unique_per_pair()
    {
        await using var db = Open();
        var duplicate = new Conversation { PairKey = Conversation.KeyFor(student, teacher), CreatedBy = student };
        db.Add(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(Conversation.KeyFor(teacher, student), Conversation.KeyFor(student, teacher));
    }
}
