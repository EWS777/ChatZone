using ChatZone.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Shared.Context;

public static class ChatMembershipExtensions
{
    public static async Task<bool> TryFinishSingleChatAsync(this ChatZoneDbContext dbContext, SingleChat singleChat, CancellationToken cancellationToken)
    {
        if (singleChat.FinishedAt != null) return false;

        singleChat.FinishedAt = DateTimeOffset.UtcNow;
        dbContext.SingleChats.Update(singleChat);
        await dbContext.SaveChangesAsync(cancellationToken);

        await dbContext.SetNoActiveChatAsync([singleChat.IdFirstPerson, singleChat.IdSecondPerson], cancellationToken);
        return true;
    }

    public static async Task RemoveGroupMemberAsync(this ChatZoneDbContext dbContext, GroupMember groupMember, CancellationToken cancellationToken)
    {
        dbContext.GroupMembers.Remove(groupMember);
        await dbContext.SaveChangesAsync(cancellationToken);
        await dbContext.SetNoActiveChatAsync([groupMember.IdGroupMember], cancellationToken);
        await dbContext.ChangeUserCountAsync(groupMember.IdChat, -1, cancellationToken);
    }
    
    public static async Task<List<int>> DeleteGroupChatDataAsync(this ChatZoneDbContext dbContext, int idGroup, CancellationToken cancellationToken)
    {
        var idMembers = await dbContext.GroupMembers
            .Where(x => x.IdChat == idGroup)
            .Select(x => x.IdGroupMember)
            .ToListAsync(cancellationToken);

        await dbContext.SetNoActiveChatAsync(idMembers.ToArray(), cancellationToken);
        await dbContext.GroupMembers.Where(x => x.IdChat == idGroup).ExecuteDeleteAsync(cancellationToken);
        await dbContext.BlockedGroupMembers.Where(x => x.IdChat == idGroup).ExecuteDeleteAsync(cancellationToken);
        await dbContext.GroupMessages.Where(x => x.IdChat == idGroup).ExecuteDeleteAsync(cancellationToken);
        await dbContext.GroupChats.Where(x => x.IdGroupChat == idGroup).ExecuteDeleteAsync(cancellationToken);

        return idMembers;
    }
}
