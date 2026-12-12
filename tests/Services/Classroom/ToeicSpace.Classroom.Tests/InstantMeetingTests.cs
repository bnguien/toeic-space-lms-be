using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.CreateInstantMeeting;
using ToeicSpace.Classroom.Application.Features.InstantMeetings.Commands.EndInstantMeeting;
using ToeicSpace.Classroom.Application.Features.InstantMeetings.Queries.GetActiveInstantMeeting;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed partial class GoogleMeetIntegrationTests
{
    private static ClassAccessService Access(ClassroomDbContext db) =>
        new(new ClassRepository(db), new EnrollmentRepository(db));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Instant_room_without_sessions_is_reused_and_end_is_idempotent(bool failEnd)
    {
        var f = Setup();
        var db = f.Db;
        db.ClassSessions.Remove(f.Session);
        db.SaveChanges();
        await Connect(f.Operations, f.Teacher);
        var repository = new InstantMeetingRepository(db, f.Clock);
        var create = new CreateInstantMeetingHandler(Access(db), repository, f.Operations, f.Clock);
        var read = new GetActiveInstantMeetingHandler(Access(db), repository);
        var end = new EndInstantMeetingHandler(Access(db), repository, f.Operations, f.Clock);
        var id = f.Session.ClassId;
        var query = new GetActiveInstantMeetingQuery(id, f.Student, "User");
        Assert.Null(await read.Handle(query, default));
        var room = await create.Handle(new(id, f.Teacher), default);
        Assert.True(room.CanEnd);
        Assert.Equal(room, await create.Handle(new(id, f.Teacher), default));
        Assert.Equal(1, f.Google.Created);
        Assert.Empty(db.ClassSessions);
        var student = await read.Handle(query, default);
        Assert.Equal(room.MeetingUrl, student!.MeetingUrl);
        Assert.False(student.CanEnd);
        await Assert.ThrowsAsync<ClassRuleException>(() => create.Handle(new(id, Guid.NewGuid()), default));
        await Assert.ThrowsAsync<ClassRuleException>(() => end.Handle(new(id, f.Student, room.Id), default));
        await Assert.ThrowsAsync<ClassRuleException>(() => read.Handle(query with { ActorId = Guid.NewGuid() }, default));
        f.Google.FailEnd = failEnd;
        var command = new EndInstantMeetingCommand(id, f.Teacher, room.Id);
        var ended = await end.Handle(command, default);
        Assert.Equal(!failEnd, ended.ConferenceEndConfirmed);
        Assert.Equal("Ended", ended.Status);
        Assert.Equal(ended, await end.Handle(command, default));
        Assert.Null(await read.Handle(query, default));
        var messages = db.Set<LmsOutboxMessage>().Where(x => x.Payload.Contains("InstantMeeting")).ToList();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, x =>
        {
            Assert.Contains(f.Student.ToString(), x.Payload);
            Assert.Contains(room.Id.ToString(), x.Payload);
            Assert.DoesNotContain(room.MeetingUrl!, x.Payload);
        });
    }

    [Theory]
    [InlineData("google_connection_required")]
    [InlineData("credential_revoked")]
    [InlineData("google_meet_scope_missing")]
    [InlineData("google_meet_unavailable")]
    public async Task Failed_creation_does_not_publish_a_room(string code)
    {
        var f = Setup();
        if (code != "google_connection_required") await Connect(f.Operations, f.Teacher);
        f.Google.FailCreate = code == "google_meet_unavailable";
        f.Google.MissingScope = code == "google_meet_scope_missing";
        f.Google.RevokeRefresh = code == "credential_revoked";
        var repository = new InstantMeetingRepository(f.Db, f.Clock);
        var create = new CreateInstantMeetingHandler(Access(f.Db), repository, f.Operations, f.Clock);
        var ex = await Assert.ThrowsAsync<ClassRuleException>(() =>
            create.Handle(new(f.Session.ClassId, f.Teacher), default));
        Assert.Equal(code, ex.Code);
        Assert.Empty(f.Db.InstantMeetings.Where(x => x.EndedAt == null));
        Assert.Empty(f.Db.Set<LmsOutboxMessage>().Where(x => x.Payload.Contains("InstantMeeting")));
    }

    [Fact]
    public async Task Lost_activation_write_leaves_only_a_recoverable_reservation()
    {
        var f = Setup();
        await Connect(f.Operations, f.Teacher);
        var repository = new InstantMeetingRepository(f.Db, f.Clock);
        var create = new CreateInstantMeetingHandler(Access(f.Db), repository, f.Operations, f.Clock);
        void FailActivation(object? sender, SavingChangesEventArgs args)
        {
            if (f.Db.InstantMeetings.Local.Any(x => x.IsActive)) throw new DbUpdateException("Write failed");
        }
        f.Db.SavingChanges += FailActivation;
        await Assert.ThrowsAsync<DbUpdateException>(() => create.Handle(new(f.Session.ClassId, f.Teacher), default));
        f.Db.SavingChanges -= FailActivation;
        f.Db.ChangeTracker.Clear();
        Assert.Equal(1, f.Google.Created);
        Assert.Null(await repository.ActiveAsync(f.Session.ClassId, default));
        Assert.Empty(f.Db.Set<LmsOutboxMessage>().Where(x => x.Payload.Contains("InstantMeeting")));
        f.Clock.Value = f.Clock.Value.AddMinutes(6);
        await f.Operations.ReconcileInstantMeetingsAsync(default);
        Assert.NotNull(f.Db.InstantMeetings.Single().EndedAt);
        Assert.Equal(1, f.Google.Created);
    }

    [Fact]
    public async Task Reconciliation_waits_for_first_conference_then_observes_external_end()
    {
        var f = Setup();
        await Connect(f.Operations, f.Teacher);
        var repository = new InstantMeetingRepository(f.Db, f.Clock);
        var create = new CreateInstantMeetingHandler(Access(f.Db), repository, f.Operations, f.Clock);
        await create.Handle(new(f.Session.ClassId, f.Teacher), default);
        await f.Operations.ReconcileInstantMeetingsAsync(default);
        Assert.NotNull(await repository.ActiveAsync(f.Session.ClassId, default));
        f.Google.ConferenceRunning = true;
        await f.Operations.ReconcileInstantMeetingsAsync(default);
        f.Google.ConferenceRunning = false;
        await f.Operations.ReconcileInstantMeetingsAsync(default);
        Assert.Null(await repository.ActiveAsync(f.Session.ClassId, default));
    }
}
