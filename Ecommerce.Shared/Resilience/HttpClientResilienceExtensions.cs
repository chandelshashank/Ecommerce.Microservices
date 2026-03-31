using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;

namespace Ecommerce.Shared.Resilience;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERNS USED IN THIS FILE:
// ─────────────────────────────────────────────────────────────────────────────
//
// 1. RETRY with Exponential Back-off + Jitter (Polly v8)
//    When an HTTP call fails (5xx, timeout), Polly retries it up to 3 times.
//    Exponential delay: 200ms → 400ms → 800ms (approx), plus random jitter
//    so all clients don't retry at the exact same millisecond ("thundering herd").
//
// 2. CIRCUIT BREAKER (Polly v8)
//    Tracks the failure rate over a 30-second sliding window.
//    If >50% of at least 8 requests fail → the circuit OPENS (all calls fail
//    immediately for 20 seconds without hitting the downstream service).
//    After 20 seconds → HALF-OPEN: one test request is allowed through.
//    If it succeeds → circuit CLOSES and normal traffic resumes.
//    This protects a failing downstream from being overwhelmed.
//
// 3. TIMEOUT (Polly v8)
//    - Per-attempt timeout (5 sec): each individual HTTP call.
//    - Total timeout (15 sec): including all retries.
//
// 4. RATE LIMITING (ASP.NET Core built-in)
//    - Global fixed-window limiter: 100 requests/minute per IP.
//    - Named "OrderPlacement" policy: 20 requests/minute (tighter limit
//      for flash/festival sales so the order pipeline isn't overwhelmed).
//
// ─────────────────────────────────────────────────────────────────────────────

public static class HttpClientResilienceExtensions
{
    /// <summary>
    /// Registers a named HttpClient with the full Polly v8 resilience pipeline.
    /// Used by the Order Service to call the Product Service synchronously.
    /// </summary>
    public static IServiceCollection AddResilientHttpClient(
        this IServiceCollection services,
        string clientName,
        string baseAddress)
    {
        services.AddHttpClient(clientName, client =>
        {
            client.BaseAddress = new Uri(baseAddress);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        })
        .AddStandardResilienceHandler(options =>
        {
            // ── RETRY STRATEGY ──
            // Automatically retries transient HTTP failures (500, 502, 503, 408, timeouts)
            // with exponential back-off + jitter to avoid thundering herd.
            options.Retry.MaxRetryAttempts = 3;
            options.Retry.Delay = TimeSpan.FromMilliseconds(200);
            options.Retry.UseJitter = true;
            options.Retry.OnRetry = args =>
            {
                // Structured log — picked up by Azure Monitor / AWS CloudWatch
                args.Context.Properties.TryGetValue(new ResiliencePropertyKey<ILogger>("Logger"), out var logger);
                logger?.LogWarning(
                    "Resilience retry #{Attempt} for {Client} after {Delay}ms",
                    args.AttemptNumber, clientName, args.RetryDelay.TotalMilliseconds);
                return default;
            };

            // ── PER-ATTEMPT TIMEOUT ──
            // If a single HTTP call takes longer than 5 seconds → abort that attempt
            // and let the retry strategy try the next one.
            options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);

            // ── CIRCUIT BREAKER ──
            // Monitors the success/failure ratio over a sliding window.
            // When too many failures occur, the circuit "opens" and all subsequent
            // calls fail immediately (fast-fail) without wasting resources.
            options.CircuitBreaker.FailureRatio = 0.5;         // >50% failures → open
            options.CircuitBreaker.MinimumThroughput = 8;       // need at least 8 calls to evaluate
            options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
            options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(20);

            // Circuit state-change event handlers — useful for alerting/dashboards
            options.CircuitBreaker.OnOpened = args =>
            {
                args.Context.Properties.TryGetValue(new ResiliencePropertyKey<ILogger>("Logger"), out var logger);
                logger?.LogError(
                    "Circuit OPENED for {Client} — downstream is failing. " +
                    "All requests will fast-fail for the next {BreakDuration}s.",
                    clientName, 20);
                return default;
            };
            options.CircuitBreaker.OnClosed = args =>
            {
                args.Context.Properties.TryGetValue(new ResiliencePropertyKey<ILogger>("Logger"), out var logger);
                logger?.LogInformation("Circuit CLOSED for {Client} — downstream recovered, normal traffic resumed.", clientName);
                return default;
            };
            options.CircuitBreaker.OnHalfOpened = args =>
            {
                args.Context.Properties.TryGetValue(new ResiliencePropertyKey<ILogger>("Logger"), out var logger);
                logger?.LogWarning("Circuit HALF-OPEN for {Client} — sending a test request to check if downstream is healthy.", clientName);
                return default;
            };

            // ── TOTAL REQUEST TIMEOUT ──
            // The maximum wall-clock time for the entire operation (including all retries).
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
        });

        return services;
    }

    /// <summary>
    /// Adds ASP.NET Core rate limiting middleware configuration.
    /// Protects the system during traffic spikes (e.g. festival sales).
    /// Call <c>app.UseRateLimiter()</c> in the pipeline to activate.
    /// </summary>
    public static IServiceCollection AddEcommerceRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            // Return HTTP 429 (Too Many Requests) when the limit is exceeded
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // ── GLOBAL RATE LIMITER ──
            // Fixed-window: each IP address gets 100 requests per minute.
            // During a festival sale, this prevents any single client from
            // consuming all available throughput.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,                      // max requests per window
                        Window = TimeSpan.FromMinutes(1),       // window duration
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 10                         // requests queued when limit reached
                    }));

            // ── NAMED POLICY: "OrderPlacement" ──
            // Tighter limit for the order placement endpoint because each order
            // triggers an async saga (inventory → payment → completion).
            // Use [EnableRateLimiting("OrderPlacement")] on the controller action.
            options.AddFixedWindowLimiter("OrderPlacement", cfg =>
            {
                cfg.PermitLimit = 20;
                cfg.Window = TimeSpan.FromMinutes(1);
                cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                cfg.QueueLimit = 5;
            });
        });

        return services;
    }
}
