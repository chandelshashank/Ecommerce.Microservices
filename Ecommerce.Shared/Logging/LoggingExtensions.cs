using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ecommerce.Shared.Logging;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERN: Structured Logging for Cloud Observability
// ─────────────────────────────────────────────────────────────────────────────
// All log calls use message templates with named placeholders (e.g. {OrderId})
// rather than string interpolation. This enables:
//   - Azure Monitor / Application Insights to index and query by those fields
//   - AWS CloudWatch Logs Insights to parse structured JSON logs
//   - Grafana/Loki to filter by structured properties
//
// DEPLOYMENT NOTE:
//   Azure: AddOpenTelemetry().UseAzureMonitor() in each service's Program.cs
//          exports traces + logs to Application Insights via the OTLP pipeline.
//   AWS:   Use Serilog.Sinks.AwsCloudWatch or the AWS Distro for OpenTelemetry
//          to ship logs to CloudWatch. ECS Fargate's awslogs driver also captures
//          stdout automatically — structured JSON is searchable in CloudWatch Insights.
// ─────────────────────────────────────────────────────────────────────────────

public static class LoggingExtensions
{
    /// <summary>
    /// Configures structured logging with Console + Debug sinks.
    /// For cloud monitoring, pair with:
    ///   Azure: <c>builder.Services.AddOpenTelemetry().UseAzureMonitor()</c>
    ///   AWS:   <c>builder.Host.UseSerilog() with CloudWatch sink</c>
    /// </summary>
    public static IServiceCollection AddEcommerceLogging(this IServiceCollection services, string serviceName)
    {
        services.AddLogging(logging =>
        {
            // Console sink — captured by container orchestrators (ECS Fargate / Azure Container Apps)
            logging.AddConsole();

            // Debug sink — visible in Visual Studio Output window during local development
            logging.AddDebug();

            logging.SetMinimumLevel(LogLevel.Information);

            // Suppress noisy framework logs so our business logs stand out
            logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
            logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
            logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        });

        return services;
    }
}
