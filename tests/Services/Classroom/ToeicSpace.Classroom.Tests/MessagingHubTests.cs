using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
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
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.DTOs.Messaging;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.StartConversation;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Repositories;
using ToeicSpace.Classroom.Infrastructure.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class MessagingHubTests
{
    /// <summary>Production keeps ClassroomHub hidden (Posts preview) but MessagingHub must work there.</summary>
    [Fact]
    public async Task Messaging_hub_is_available_in_production_and_targets_participants_only()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Jwt:Issuer"] = builder.Configuration["Jwt:Audience"] = "hub-test";
        builder.Configuration["SignalR:Mode"] = "SingleInstance";
        builder.Services.AddToeicSpaceJwtAuthentication(builder.Configuration, key);
        AuthorizationPolicies.Register(builder.Services);
        builder.AddClassroomHub();
        builder.AddMessagingHub();
        var database = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<ClassroomDbContext>(options => options.UseInMemoryDatabase(database));
        builder.Services.AddApplicationServices();
        builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
        builder.Configuration["Messaging:Encryption:ActiveKeyId"] = "hub";
        builder.Configuration["Messaging:Encryption:Keys:hub"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        builder.Services.AddMessageEncryption(builder.Configuration);
        builder.Services.AddScoped<IMessagingRepository, MessagingRepository>();
        await using var app = builder.Build();
        app.MapClassroomHub();
        app.MapMessagingHub();
        app.MapGet("/probe", () => "ok").RequireAuthorization(AuthorizationPolicies.MessagingAccess);
        app.UseAuthentication();
        app.UseAuthorization();
        await app.StartAsync(ct);
        var address = app.Urls.Single();
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        const string negotiate = "/hubs/messages/negotiate?negotiateVersion=1";

        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/hubs/classroom/negotiate?negotiateVersion=1", null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync(negotiate, null, ct)).StatusCode);

        string Token(Guid subject, string role, string? scope = null)
        {
            var claims = new List<Claim> { new("sub", subject.ToString()), new("role", role) };
            if (scope != null) claims.Add(new Claim(AccessTokenDefaults.ScopeClaim, scope));
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateJwtSecurityToken(new SecurityTokenDescriptor
            {
                Issuer = "hub-test", Audience = "hub-test", TokenType = AccessTokenDefaults.TokenType,
                Subject = new ClaimsIdentity(claims), Expires = DateTime.UtcNow.AddMinutes(3),
                SigningCredentials = new SigningCredentials(new ECDsaSecurityKey(key), AccessTokenDefaults.Algorithm)
            }));
        }

        http.DefaultRequestHeaders.Authorization = new("Bearer", Token(Guid.NewGuid(), "Admin"));
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync(negotiate, null, ct)).StatusCode);

        // access_token in the query is honoured on the hub path only, never on API routes or negotiate.
        var queryToken = Token(Guid.NewGuid(), "User");
        http.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"/probe?access_token={queryToken}", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync($"{negotiate}&access_token={queryToken}", null, ct)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", queryToken);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/probe", ct)).StatusCode);
        // Agent (read-only) tokens are refused on the hub.
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token(Guid.NewGuid(), "User", AccessTokenDefaults.AgentReadScope));
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync(negotiate, null, ct)).StatusCode);

        var teacher = new ClassroomActor(Guid.NewGuid(), false, true, false);
        var student = new ClassroomActor(Guid.NewGuid(), false, false, true);
        var stranger = new ClassroomActor(Guid.NewGuid(), false, false, true);
        await using (var seed = app.Services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<ClassroomDbContext>();
            var room = new Class { Code = "A", Name = "A", Status = ClassStatus.Active };
            db.AddRange(room, new ClassInstructor { ClassId = room.Id, TeacherId = teacher.UserId },
                new ClassEnrollment { ClassId = room.Id, StudentId = student.UserId });
            await db.SaveChangesAsync(ct);
        }

        async Task<Socket> Connect(Guid id, string role)
        {
            var token = Token(id, role);
            http.DefaultRequestHeaders.Authorization = new("Bearer", token);
            var response = await http.PostAsync(negotiate, null, ct);
            response.EnsureSuccessStatusCode();
            var connection = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct))
                .RootElement.GetProperty("connectionToken").GetString();
            var socket = new Socket(ct);
            // Browsers cannot set headers on WebSockets: the token travels in the query, as for ClassroomHub.
            await socket.Open(new Uri(address.Replace("http:", "ws:") + $"{MessagingHub.Path}?id={connection}&access_token={token}"));
            return socket;
        }

        using var teacherSocket = await Connect(teacher.UserId, "Teacher");
        using var studentSocket = await Connect(student.UserId, "User");
        using var strangerSocket = await Connect(stranger.UserId, "User");
        // Connections register in OnConnectedAsync, right after the handshake reply.
        var realtime = app.Services.GetRequiredService<MessagingRealtime>();
        while (realtime.ConnectionCount < 3) await Task.Delay(20, ct);

        MessageDto sent;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var conversation = await sender.Send(new StartConversationCommand(teacher, student.UserId), ct);
            sent = await sender.Send(new SendMessageCommand(teacher, conversation.Id, "Xin chào"), ct);
        }
        foreach (var socket in new[] { teacherSocket, studentSocket })
        {
            var (target, body) = await socket.Next();
            Assert.Equal("MessageCreated", target);
            Assert.Equal(sent.Id, body.GetProperty("message").GetProperty("id").GetGuid());
            Assert.Equal("Xin chào", body.GetProperty("message").GetProperty("content").GetString());
        }

        // The stranger's first frame must be this direct one: the conversation's message never reached it.
        var probe = Guid.NewGuid();
        await app.Services.GetRequiredService<IMessagingRealtime>().PublishAsync(MessagingChangeKind.ConversationRead,
            new MessagingChange(probe, Guid.NewGuid(), stranger.UserId, DateTime.UtcNow, null), [stranger.UserId]);
        var (name, frame) = await strangerSocket.Next();
        Assert.Equal(("ConversationRead", probe), (name, frame.GetProperty("eventId").GetGuid()));

        // Server-to-client only: a client cannot invoke the event names (or anything else) to forge events.
        foreach (var target in new[] { "MessageCreated", "ConversationRead", "SendMessage" })
        {
            var error = await strangerSocket.Invoke(target, frame);
            Assert.Equal($"Failed to invoke '{target}' due to an error on the server. HubException: Method does not exist.", error);
        }
        await app.StopAsync(ct);
    }

    private sealed class Socket(CancellationToken ct) : IDisposable
    {
        private readonly ClientWebSocket socket = new();
        private readonly Queue<string> pending = new();
        public void Dispose() => socket.Dispose();

        public async Task Open(Uri uri)
        {
            await socket.ConnectAsync(uri, ct);
            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("""{"protocol":"json","version":1}""" + '\u001e')),
                WebSocketMessageType.Text, true, ct);
            Assert.False((await Read()).TryGetProperty("error", out _));
        }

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

        /// <summary>Invokes a hub method and returns the completion error (null when it succeeded).</summary>
        public async Task<string?> Invoke(string target, JsonElement argument)
        {
            var id = Guid.NewGuid().ToString("N");
            var json = JsonSerializer.Serialize(new { type = 1, invocationId = id, target, arguments = new[] { argument } });
            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json + '\u001e')), WebSocketMessageType.Text, true, ct);
            var item = await Read();
            Assert.Equal((3, id), (item.GetProperty("type").GetInt32(), item.GetProperty("invocationId").GetString()));
            return item.TryGetProperty("error", out var error) ? error.GetString() : null;
        }

        public async Task<(string Target, JsonElement Body)> Next()
        {
            var item = await Read();
            Assert.Equal(1, item.GetProperty("type").GetInt32());
            return (item.GetProperty("target").GetString()!, item.GetProperty("arguments")[0]);
        }
    }
}
