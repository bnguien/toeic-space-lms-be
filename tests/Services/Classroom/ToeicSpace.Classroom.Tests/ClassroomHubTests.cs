using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using ToeicSpace.BuildingBlocks.Security.Extensions;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.Hubs;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassroomHubTests
{
    [Theory]
    [InlineData("Testing")]
    [InlineData("Production")]
    public async Task Authenticated_socket_rechecks_each_membership(string environment)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Logging.ClearProviders();
        var gateway = Environment.GetEnvironmentVariable("CLASSROOM_TEST_GATEWAY_PORT");
        var proxied = environment == "Testing" && int.TryParse(gateway, out _);
        builder.WebHost.UseUrls(proxied ? "http://127.0.0.1:5027" : "http://127.0.0.1:0");
        builder.Configuration["Jwt:Issuer"] = builder.Configuration["Jwt:Audience"] = "hub-test";
        builder.Configuration["SignalR:Mode"] = "SingleInstance";
        builder.Services.AddToeicSpaceJwtAuthentication(builder.Configuration, key);
        AuthorizationPolicies.Register(builder.Services);
        builder.AddClassroomHub();
        var database = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<ClassroomDbContext>(options => options.UseInMemoryDatabase(database));
        builder.Services.AddApplicationServices();
        builder.Services.AddScoped<IClassRepository, ClassRepository>();
        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        builder.Services.AddScoped<ITeacherReadRepository, TeacherReadRepository>();
        await using var app = builder.Build();
        app.MapClassroomHub();
        app.UseAuthentication();
        app.UseAuthorization();
        await app.StartAsync(ct);
        var address = proxied ? $"http://127.0.0.1:{gateway}" : app.Urls.Single();
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        const string negotiate = "/hubs/classroom/negotiate?negotiateVersion=1";
        var anonymous = await http.PostAsync(negotiate, null, ct);
        if (environment == "Production")
        {
            Assert.Equal(HttpStatusCode.NotFound, anonymous.StatusCode);
            return;
        }
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        string Token(string subject, string role)
        {
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateJwtSecurityToken(new SecurityTokenDescriptor
            {
                Issuer = "hub-test", Audience = "hub-test", TokenType = AccessTokenDefaults.TokenType,
                Subject = new ClaimsIdentity([new Claim("sub", subject), new Claim("role", role)]),
                Expires = DateTime.UtcNow.AddMinutes(3),
                SigningCredentials = new SigningCredentials(new ECDsaSecurityKey(key), AccessTokenDefaults.Algorithm)
            }));
        }
        foreach (var invalid in new[] { "invalid", Guid.Empty.ToString() })
        {
            http.DefaultRequestHeaders.Authorization = new("Bearer", Token(invalid, "User"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync(negotiate, null, ct)).StatusCode);
        }
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var room = new Class { Code = "A" };
        var other = new Class { Code = "B" };
        var student = new ClassEnrollment { ClassId = room.Id, StudentId = Guid.NewGuid() };
        var teacher = new ClassInstructor { ClassId = room.Id, TeacherId = Guid.NewGuid() };
        db.AddRange(room, other, student, teacher);
        db.SaveChanges();
        async Task<Socket> Connect(Guid id, string role)
        {
            var token = Token(id.ToString(), role);
            http.DefaultRequestHeaders.Authorization = new("Bearer", token);
            var response = await http.PostAsync(negotiate, null, ct);
            response.EnsureSuccessStatusCode();
            var negotiation = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)).RootElement;
            var connection = negotiation.GetProperty("connectionToken").GetString();
            var socket = new Socket(ct);
            await socket.Open(new Uri(address.Replace("http:", "ws:") +
                $"/hubs/classroom?id={connection}&access_token={token}"));
            return socket;
        }
        using var first = await Connect(student.StudentId, "User");
        using var second = await Connect(student.StudentId, "User");
        using var staff = await Connect(teacher.TeacherId, "Teacher");
        using var admin = await Connect(Guid.NewGuid(), "Admin");
        await first.Join(other.Id, false);
        await first.Join(Guid.Empty, false);
        await first.Join("classroom:" + room.Id, false);
        await staff.Join(other.Id, false);
        foreach (var client in new[] { first, second, staff, admin }) await client.Join(room.Id);
        await first.Join(room.Id);
        var post = new ClassPost { ClassId = room.Id, PostType = "Discussion", Content = "private" };
        db.Add(post);
        await db.SaveChangesAsync(ct);
        foreach (var client in new[] { first, second, staff, admin }) await client.Expect("PostCreated", post.Id);
        await first.Leave(room.Id);
        await first.Leave(room.Id);
        post.Content = "edited";
        await db.SaveChangesAsync(ct);
        await second.Expect("PostUpdated", post.Id);
        await staff.Expect("PostUpdated", post.Id);
        await admin.Expect("PostUpdated", post.Id);
        await first.Join(room.Id);
        student.WithdrawnAt = teacher.UnassignedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        post.IsPinned = true;
        await db.SaveChangesAsync(ct);
        await admin.Expect("PostPinnedChanged", post.Id);
        // Next invocation must receive a completion first, with no queued event on revoked tabs.
        foreach (var client in new[] { first, second, staff }) await client.Join(room.Id, false);
        using var reconnect = await Connect(student.StudentId, "User");
        await reconnect.Join(room.Id, false);
        student.WithdrawnAt = null;
        await db.SaveChangesAsync(ct);
        await reconnect.Join(room.Id);
        db.Teachers.Add(new TeacherReadModel { TeacherId = student.StudentId, Role = "User", Status = "Suspended" });
        await db.SaveChangesAsync(ct);
        await reconnect.Join(room.Id, false);
        room.Status = ClassStatus.Deleted;
        await db.SaveChangesAsync(ct);
        post.AllowReplies = false;
        await db.SaveChangesAsync(ct);
        await admin.Join(room.Id, false);
        first.Dispose();
        second.Dispose();
        admin.Dispose();
        staff.Dispose();
        reconnect.Dispose();
        await app.StopAsync(ct);
    }

    private sealed class Socket(CancellationToken ct) : IDisposable
    {
        private readonly ClientWebSocket socket = new();
        private readonly Queue<string> pending = new();
        private int sequence;
        public void Dispose() => socket.Dispose();

        public async Task Open(Uri uri)
        {
            await socket.ConnectAsync(uri, ct);
            await Send(new { protocol = "json", version = 1 });
            Assert.False((await Read()).TryGetProperty("error", out _));
        }

        private Task Send(object value) => socket.SendAsync(new ArraySegment<byte>(
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value) + '\u001e')), WebSocketMessageType.Text, true, ct);

        private async Task<JsonElement> Read()
        {
            while (true)
            {
                if (pending.Count == 0)
                {
                    using var data = new MemoryStream();
                    var bytes = new byte[4096];
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await socket.ReceiveAsync(new ArraySegment<byte>(bytes), ct);
                        Assert.NotEqual(WebSocketMessageType.Close, part.MessageType);
                        data.Write(bytes, 0, part.Count);
                    } while (!part.EndOfMessage);
                    foreach (var json in Encoding.UTF8.GetString(data.ToArray()).Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
                        pending.Enqueue(json);
                }
                var item = JsonSerializer.Deserialize<JsonElement>(pending.Dequeue());
                if (!item.TryGetProperty("type", out var type) || type.GetInt32() != 6) return item;
            }
        }

        public Task Join(object id, bool success = true) => Invoke("JoinClassroom", id, success);
        public Task Leave(Guid id) => Invoke("LeaveClassroom", id, true);
        private async Task Invoke(string target, object id, bool success)
        {
            var invocationId = (++sequence).ToString();
            await Send(new { type = 1, invocationId, target, arguments = new[] { id } });
            var item = await Read();
            Assert.Equal(3, item.GetProperty("type").GetInt32());
            Assert.Equal(invocationId, item.GetProperty("invocationId").GetString());
            Assert.Equal(success, !item.TryGetProperty("error", out _));
        }

        public async Task Expect(string name, Guid id)
        {
            var item = await Read();
            Assert.Equal(name, item.GetProperty("target").GetString());
            var body = item.GetProperty("arguments")[0];
            Assert.Equal(id, body.GetProperty("postId").GetGuid());
            Assert.Equal(5, body.EnumerateObject().Count());
        }
    }
}
