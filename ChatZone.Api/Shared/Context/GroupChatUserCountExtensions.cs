using Microsoft.EntityFrameworkCore;

namespace ChatZone.Shared.Context;

public static class GroupChatUserCountExtensions
{
    public static Task ChangeUserCountAsync(this ChatZoneDbContext dbContext, int idGroup, int difference, CancellationToken cancellationToken) =>
        dbContext.GroupChats
            .Where(x => x.IdGroupChat == idGroup)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserCount, x => x.UserCount + difference), cancellationToken);
}
