using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace My_Life_Admin.Endpoints;

public static class AuthRateLimiting
{
    public const string PolicyName = "auth";
    public const int PermitsPerMinute = 10;

    public static IServiceCollection AddAuthRateLimiter(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                GetClientKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PermitsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });

    // Behind a Cloudflare tunnel the header is CF-Connecting-IP, which Cloudflare always sets itself.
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
