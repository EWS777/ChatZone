using Microsoft.EntityFrameworkCore;

namespace ChatZone.Shared.Context;

public static class GroupChatUserCountExtensions
{
    //Calculate GroupChat.UserCount
    public static Task RefreshUserCountAsync(this ChatZoneDbContext dbContext, int idGroup, CancellationToken cancellationToken) =>
        dbContext.GroupChats
            .Where(x => x.IdGroupChat == idGroup)
            .ExecuteUpdateAsync(s => s.SetProperty(
                x => x.UserCount,
                x => dbContext.GroupMembers.Count(m => m.IdChat == x.IdGroupChat)), cancellationToken);
}
