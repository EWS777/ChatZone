using ChatZone.Core.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Shared.Context;

public static class CheckActiveChat
{
    public static async Task<bool> TrySetActiveChatAsync(this ChatZoneDbContext dbContext, int[] idPersons, CancellationToken cancellationToken) =>
        await dbContext.Persons
            .Where(x => idPersons.Contains(x.IdPerson) && !x.HasActiveChat && x.Role != PersonRole.Deleted)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.HasActiveChat, true), cancellationToken) == idPersons.Length;

    public static Task SetNoActiveChatAsync(this ChatZoneDbContext dbContext, int[] idPersons, CancellationToken cancellationToken) =>
        dbContext.Persons
            .Where(x => idPersons.Contains(x.IdPerson))
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.HasActiveChat, false), cancellationToken);
}
