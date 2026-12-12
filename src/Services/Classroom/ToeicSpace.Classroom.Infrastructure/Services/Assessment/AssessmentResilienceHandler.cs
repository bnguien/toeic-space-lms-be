using System.Net;

namespace ToeicSpace.Classroom.Infrastructure.Services.Assessment;

/// <summary>One circuit per typed client handler. Only bodyless GET requests can be replayed.</summary>
public sealed class AssessmentResilienceHandler(TimeProvider clock) : DelegatingHandler
{
    private const int FailureThreshold = 3;
    private static readonly TimeSpan BreakDuration = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ReadAttemptTimeout = TimeSpan.FromSeconds(3);
    private readonly object gate = new();
    private int failures;
    private long generation;
    private DateTimeOffset? openUntil;
    private bool probing;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var retryable = request.Method == HttpMethod.Get && request.Content is null;
        for (var attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            var (ticket, probe) = Enter();
            bool? failed = null;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                if (retryable) timeout.CancelAfter(ReadAttemptTimeout);
                using var replay = attempt == 0 ? null : CopyRead(request);
                HttpResponseMessage response;
                try
                {
                    response = await base.SendAsync(replay ?? request, timeout.Token);
                }
                catch (OperationCanceledException ex) when (!ct.IsCancellationRequested && timeout.IsCancellationRequested)
                {
                    throw new TimeoutException("Assessment request attempt timed out.", ex);
                }

                failed = IsTransient(response.StatusCode);
                if (!failed.Value || !retryable || probe || attempt >= 2)
                    return response;

                response.Dispose();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested
                && ex is (TimeoutException or HttpRequestException { HttpRequestError:
                    HttpRequestError.Unknown or HttpRequestError.NameResolutionError
                    or HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded }))
            {
                failed = true;
                if (!retryable || probe || attempt >= 2) throw;
            }
            finally
            {
                Complete(ticket, probe, failed);
            }

            await Task.Delay(TimeSpan.FromMilliseconds((150 << attempt) + Random.Shared.Next(0, 76)), clock, ct);
        }
    }

    private (long Ticket, bool Probe) Enter()
    {
        lock (gate)
        {
            if (openUntil is null) return (generation, false);
            if (probing || clock.GetUtcNow() < openUntil.Value)
                throw new AssessmentCircuitOpenException();
            probing = true;
            return (generation, true);
        }
    }

    private void Complete(long ticket, bool probe, bool? failed)
    {
        lock (gate)
        {
            if (ticket != generation) return;
            if (probe)
            {
                probing = false;
                if (failed is null) return;
            }

            if (failed == false)
            {
                failures = 0;
                openUntil = null;
            }
            else if (failed == true && (probe || ++failures >= FailureThreshold))
            {
                openUntil = clock.GetUtcNow() + BreakDuration;
                generation++;
            }
        }
    }

    internal static bool IsTransient(HttpStatusCode status) => status is
        HttpStatusCode.RequestTimeout or HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway
        or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    private static HttpRequestMessage CopyRead(HttpRequestMessage request)
    {
        var replay = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };
        foreach (var header in request.Headers)
            replay.Headers.TryAddWithoutValidation(header.Key, header.Value);
        foreach (var option in request.Options)
            replay.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        return replay;
    }
}

internal sealed class AssessmentCircuitOpenException : Exception;
