using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace ChatZone.Shared.RateLimiting;

public static class HttpRateLimiter
{
    //policies for endpoints ([EnableRateLimiting(HttpRateLimiter.Auth)])
    public const string Auth = "Auth";
    public const string Email = "Email";
    public const string Refresh = "Refresh";
    
    public static void Configure(RateLimiterOptions options, RequestLimitOptions limits)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = AddRetryAfterHeader;

        //applied to every request: first the limit of the IP address, then the limit of the user
        var ipLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => CreateIpLimit(context, limits));
        var userLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => CreateUserLimit(context, limits));
        options.GlobalLimiter = PartitionedRateLimiter.CreateChained(ipLimiter, userLimiter);

        options.AddPolicy(Auth, context => CreateRateLimit(GetIp(context), limits.Auth));
        options.AddPolicy(Email, context => CreateRateLimit(GetIp(context), limits.Email));
        options.AddPolicy(Refresh, context => CreateRateLimit(GetIp(context), limits.Refresh));
    }
    
    private static RateLimitPartition<string> CreateIpLimit(HttpContext context, RequestLimitOptions limits)
    {
        return CreateRateLimit(GetIp(context), limits.Ip);
    }

    //every user has two counters: for reading and for some changes
    private static RateLimitPartition<string> CreateUserLimit(HttpContext context, RequestLimitOptions limits)
    {
        if (IsRead(context.Request)) return CreateRateLimit($"read:{GetUserOrIp(context)}", limits.Read);

        return CreateRateLimit($"write:{GetUserOrIp(context)}", limits.Write);
    }

    private static RateLimitPartition<string> CreateRateLimit(string counterName, LimitRule rule) => RateLimitPartition.GetFixedWindowLimiter(counterName, _ => rule.CreateLimiterSettings());

    //message/get only reads the history, although it is a POST
    private static bool IsRead(HttpRequest request) => HttpMethods.IsGet(request.Method) || request.Path.StartsWithSegments("/message/get", StringComparison.OrdinalIgnoreCase);

    private static string GetIp(HttpContext context) => $"ip:{context.Connection.RemoteIpAddress}";

    private static string GetUserOrIp(HttpContext context)
    {
        var idPerson = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return idPerson is null ? GetIp(context) : $"user:{idPerson}";
    }

    private static ValueTask AddRetryAfterHeader(OnRejectedContext context, CancellationToken cancellationToken)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)) 
            context.HttpContext.Response.Headers.RetryAfter = retryAfter.TotalSeconds.ToString(CultureInfo.InvariantCulture);
        return ValueTask.CompletedTask;
    }
}
