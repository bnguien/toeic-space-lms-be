using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Middlewares;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Features.Messaging.Commands.SendMessage;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Domain.Exceptions;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class MessagingSecurityTests
{
    private static MessagingRateLimiter Limiter(MessagingRateLimitOptions options) => new(Options.Create(options));

    [Fact]
    public void Send_burst_is_limited_per_user()
    {
        using var limiter = Limiter(new MessagingRateLimitOptions { SendBurst = 3, SendBurstWindow = TimeSpan.FromMinutes(5) });
        var user = Guid.NewGuid();
        for (var i = 0; i < 3; i++) limiter.Acquire(MessagingRateLimit.Send, user);
        var error = Assert.Throws<ClassRuleException>(() => limiter.Acquire(MessagingRateLimit.Send, user));
        Assert.Equal((429, "rate_limited"), (error.StatusCode, error.Code));
        Assert.True(error.Data[MessagingRateLimiter.RetryAfterKey] is int seconds && seconds > 0);
        // Other users and the other action keep their own budgets.
        limiter.Acquire(MessagingRateLimit.Send, Guid.NewGuid());
        limiter.Acquire(MessagingRateLimit.Start, user);
    }

    [Fact]
    public void Hourly_caps_apply_after_the_burst_window()
    {
        using var limiter = Limiter(new MessagingRateLimitOptions { SendBurst = 100, SendHourly = 5, StartBurst = 100, StartHourly = 2 });
        var user = Guid.NewGuid();
        for (var i = 0; i < 5; i++) limiter.Acquire(MessagingRateLimit.Send, user);
        Assert.Equal("rate_limited", Assert.Throws<ClassRuleException>(() => limiter.Acquire(MessagingRateLimit.Send, user)).Code);
        limiter.Acquire(MessagingRateLimit.Start, user);
        limiter.Acquire(MessagingRateLimit.Start, user);
        Assert.Equal(429, Assert.Throws<ClassRuleException>(() => limiter.Acquire(MessagingRateLimit.Start, user)).StatusCode);
    }

    [Fact]
    public void Defaults_match_the_documented_limits()
    {
        var o = new MessagingRateLimitOptions();
        Assert.Equal((20, TimeSpan.FromSeconds(10), 300), (o.SendBurst, o.SendBurstWindow, o.SendHourly));
        Assert.Equal((10, TimeSpan.FromMinutes(1), 100), (o.StartBurst, o.StartBurstWindow, o.StartHourly));
    }

    [Fact]
    public void Only_send_and_get_or_create_are_limited()
    {
        var limited = typeof(MessagingController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Select(m => (m.Name, m.GetCustomAttribute<MessagingRateLimitAttribute>()?.Kind))
            .Where(x => x.Kind != null).ToDictionary(x => x.Name, x => x.Kind);
        Assert.Equal(new Dictionary<string, MessagingRateLimit?>
        {
            [nameof(MessagingController.Send)] = MessagingRateLimit.Send,
            [nameof(MessagingController.Start)] = MessagingRateLimit.Start
        }, limited);
    }

    private static async Task<(HttpResponse Response, JsonElement Body)> Render(Exception error)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/messaging/conversations/x/messages";
        context.Response.Body = new MemoryStream();
        Assert.True(await new ClassroomExceptionHandler(NullLogger<ClassroomExceptionHandler>.Instance)
            .TryHandleAsync(context, error, default));
        context.Response.Body.Position = 0;
        return (context.Response, await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body));
    }

    [Fact]
    public async Task Rate_limit_uses_the_classroom_problem_shape_with_retry_after()
    {
        using var limiter = Limiter(new MessagingRateLimitOptions { SendBurst = 1, SendBurstWindow = TimeSpan.FromMinutes(1) });
        var user = Guid.NewGuid();
        limiter.Acquire(MessagingRateLimit.Send, user);
        var error = Assert.Throws<ClassRuleException>(() => limiter.Acquire(MessagingRateLimit.Send, user));
        var (response, body) = await Render(error);
        Assert.Equal(429, response.StatusCode);
        Assert.Equal("rate_limited", body.GetProperty("code").GetString());
        Assert.Equal("Too Many Requests", body.GetProperty("title").GetString());
        Assert.True(int.Parse(response.Headers.RetryAfter!) is > 0 and <= 60);
    }

    [Theory]
    [InlineData(2001)]
    [InlineData(-1)] // a control character
    public async Task Rejected_messages_never_echo_their_content(int length)
    {
        const string marker = "SECRET-MARKER-42";
        var content = length > 0 ? marker + new string('x', length) : marker + "\u0007";
        var actor = new ClassroomActor(Guid.NewGuid(), false, true, false);
        var result = await new SendMessageValidator().ValidateAsync(new SendMessageCommand(actor, Guid.NewGuid(), content));
        Assert.False(result.IsValid);
        var error = new ClassRuleException("validation_error", result.Errors[0].ErrorMessage)
        {
            Errors = result.Errors.GroupBy(x => x.PropertyName).ToDictionary(x => x.Key, x => x.Select(f => f.ErrorMessage).ToArray())
        };
        var (_, body) = await Render(error);
        Assert.DoesNotContain(marker, body.GetRawText());
    }
}
