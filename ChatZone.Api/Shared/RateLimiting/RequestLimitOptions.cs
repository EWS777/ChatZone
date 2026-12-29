using System.Threading.RateLimiting;

namespace ChatZone.Shared.RateLimiting;

public struct LimitRule
{
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }

    public FixedWindowRateLimiterOptions CreateLimiterSettings() => new()
    {
        PermitLimit = PermitLimit,
        Window = TimeSpan.FromSeconds(WindowSeconds),
        QueueLimit = 0
    };
}

public class RequestLimitOptions
{
    public const string SectionName = "RateLimiting";
    
    public LimitRule Ip { get; set; }
    public LimitRule Read { get; set; }
    public LimitRule Write { get; set; }
    public LimitRule Auth { get; set; }
    public LimitRule Email { get; set; }
    public LimitRule Refresh { get; set; }
    public LimitRule SendMessage { get; set; }
    public LimitRule StartSearch { get; set; }
    public LimitRule HubOther { get; set; }
    
    public void ValidateLimitSettings()
    {
        //GetType => takes types from this class(it 'RequestLimitOptions.cs')
        //GetProperties => takes all public types
        foreach (var property in GetType().GetProperties().Where(x => x.PropertyType == typeof(LimitRule)))
        {
            if (property.GetValue(this) is not LimitRule { PermitLimit: > 0, WindowSeconds: > 0 })
                throw new InvalidOperationException($"{SectionName}:{property.Name} is not configured: PermitLimit and WindowSeconds must be greater than 0.");
        }
    }
}
