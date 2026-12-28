using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

namespace HoldFire.Api.Infrastructure.ClientAddress;

public sealed class ClientAddressOptions
{
    public const string Section = "ClientAddress";

    /// <summary>
    /// The networks our own proxies connect from, such as 10.0.0.0/8. Only their X-Forwarded-For is believed. Without
    /// them every user seems to come from one address, and they would use up its limits together.
    /// </summary>
    public string[] TrustedProxies { get; set; } = [];

    /// <summary>Requests for an emailed link, per client address.</summary>
    public int LinkRequestsPerHour { get; set; } = 30;

    /// <summary>Everything else that can be called without a session, per client address.</summary>
    public int SignInRequestsPerHour { get; set; } = 300;
}

/// <summary>Limits what one client address can do without signing in. Counted in each instance's memory, so the real limit grows with the number of instances.</summary>
public static class ClientAddressExtensions
{
    public const string LinkRequestLimit = nameof(LinkRequestLimit);

    public const string SignInLimit = nameof(SignInLimit);

    public static WebApplicationBuilder AddHoldFireClientAddressLimits(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();

        builder.Services
            .AddOptions<ClientAddressOptions>()
            .BindConfiguration(ClientAddressOptions.Section)
            .Validate(
                options => options.TrustedProxies.All(network => IPNetwork.TryParse(network, out _)),
                "ClientAddress:TrustedProxies must be networks such as 10.0.0.0/8.")
            .Validate(
                options => development || options.TrustedProxies.Length > 0,
                "ClientAddress:TrustedProxies is required outside the Development environment.")
            .Validate(
                options => options is { LinkRequestsPerHour: > 0, SignInRequestsPerHour: > 0 },
                "The ClientAddress limits must be positive.")
            .ValidateOnStart();

        builder.Services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ClientAddressOptions>>((forwarded, options) =>
            {
                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
                forwarded.KnownProxies.Clear();
                forwarded.KnownIPNetworks.Clear();

                // The number of proxies differs per host, so the walk back stops at the first untrusted address instead.
                forwarded.ForwardLimit = null;

                foreach (var network in options.Value.TrustedProxies)
                {
                    forwarded.KnownIPNetworks.Add(IPNetwork.Parse(network));
                }
            });

        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LinkRequestLimit, httpContext => PerHour(httpContext, options => options.LinkRequestsPerHour));
            limiter.AddPolicy(SignInLimit, httpContext => PerHour(httpContext, options => options.SignInRequestsPerHour));
        });

        return builder;
    }

    private static RateLimitPartition<string> PerHour(
        HttpContext httpContext,
        Func<ClientAddressOptions, int> limit)
    {
        var options = httpContext.RequestServices.GetRequiredService<IOptions<ClientAddressOptions>>().Value;

        return RateLimitPartition.GetFixedWindowLimiter(
            PartitionOf(httpContext.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit(options), Window = TimeSpan.FromHours(1) });
    }

    /// <summary>One IPv6 user usually holds a whole /64, so counting single addresses would limit nothing.</summary>
    private static string PartitionOf(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6 || address.AddressFamily == AddressFamily.InterNetwork)
        {
            return address.MapToIPv4().ToString();
        }

        return Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8));
    }
}
