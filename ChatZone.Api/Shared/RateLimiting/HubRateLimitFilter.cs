using System.Security.Claims;
using System.Threading.RateLimiting;
using ChatZone.Shared.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace ChatZone.Shared.RateLimiting;

public class HubRateLimitFilter(IOptions<RequestLimitOptions> options) : IHubFilter
{
    private readonly PartitionedRateLimiter<string> _sendMessage = CreateLimiter(options.Value.SendMessage);
    private readonly PartitionedRateLimiter<string> _startSearch = CreateLimiter(options.Value.StartSearch);
    private readonly PartitionedRateLimiter<string> _other = CreateLimiter(options.Value.HubOther);

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var limiter = context.HubMethodName switch
        {
            nameof(ChatZoneHub.SendMessage) => _sendMessage,
            nameof(ChatZoneHub.StartSearchSingleChat) => _startSearch,
            _ => _other
        };
        
        var idPerson = context.Context.User!.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        using var lease = limiter.AttemptAcquire(idPerson);
        if (!lease.IsAcquired) throw new HubException("Too many requests! Try again in a moment.");

        return await next(context);
    }
    
    
    private static PartitionedRateLimiter<string> CreateLimiter(LimitRule rule) => 
        PartitionedRateLimiter.Create<string, string>(idPerson => RateLimitPartition.GetFixedWindowLimiter(idPerson, _ => rule.CreateLimiterSettings()));
}
