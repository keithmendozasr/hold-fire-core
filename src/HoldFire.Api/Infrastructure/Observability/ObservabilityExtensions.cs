using HoldFire.Api.Infrastructure.DataProtection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace HoldFire.Api.Infrastructure.Observability;

/// <summary>
/// Structured JSON logs on standard output, and OpenTelemetry traces and metrics exported over OTLP (ADR 0002).
/// Request bodies and exception details are never recorded, so reasoning and "no decision" Other text cannot leak.
/// The per-request start and finish log lines are off, since they carry the query string and so the single-use image
/// token; requests are still traced, and the trace instrumentation redacts query values.
/// </summary>
public static class ObservabilityExtensions
{
    public const string ServiceName = "holdfire-api";

    private const string RequestLogCategory = "Microsoft.AspNetCore.Hosting.Diagnostics";

    private const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    public static WebApplicationBuilder AddHoldFireObservability(this WebApplicationBuilder builder)
    {
        builder.Logging
            .ClearProviders()
            .AddJsonConsole()
            .AddFilter(RequestLogCategory, LogLevel.Warning);

        var openTelemetry = builder.Services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName))
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options => options.RecordException = false))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddMeter(KeyRingHealthCheck.MeterName));

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointKey]))
        {
            openTelemetry.UseOtlpExporter();
        }

        return builder;
    }
}
