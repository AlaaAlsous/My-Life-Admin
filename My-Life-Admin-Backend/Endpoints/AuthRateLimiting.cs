using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace My_Life_Admin.Endpoints;

public static class AuthRateLimiting
{
    public const string PolicyName = "auth";
    public const int PermitsPerMinute = 10;

    // For requests that make the server open a page on the internet.
    public const string PagePolicyName = "page";
    public const int PagesPerMinute = 30;

    public static IServiceCollection AddAuthRateLimiter(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, context => LimitPerMinute(context, PermitsPerMinute));
            options.AddPolicy(PagePolicyName, context => LimitPerMinute(context, PagesPerMinute));
        });

    private static RateLimitPartition<string> LimitPerMinute(HttpContext context, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetClientKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });

    // Behind a proxy, use a header that the proxy always sets itself.
    // Without it every visitor would share one limit.
    public static IServiceCollection AddClientIpFromHeader(this IServiceCollection services, string headerName) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardedForHeaderName = headerName;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

    // One IPv6 customer usually has a whole /64 network, so the limit applies to the network.
    public static string GetClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        const int networkPrefixBytes = 8;

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes(), 0, networkPrefixBytes)
            : address.ToString();
    }
}
