using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Core.Models;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.BlockedGroupMembers.Add;

public class AddBlockedGroupMemberHandler(
    ChatZoneDbContext dbContext,
    IHubContext<ChatZoneHub> hubContext,
    ChatGroupManager chatGroupManager) : IRequestHandler<AddBlockedGroupRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(AddBlockedGroupRequest request, CancellationToken cancellationToken)
    {
        var isAdmin = await dbContext.GroupMembers.AnyAsync(x => x.IdChat == request.IdChat && x.IdGroupMember == request.IdAdminPerson && x.IsAdmin, cancellationToken);
        if (!isAdmin) return Result<bool>.Failure(new ForbiddenAccessException("You are not an owner of this group!"));

        if (request.IdBlockedPerson == request.IdAdminPerson) return Result<bool>.Failure(new ForbiddenAccessException("You can not block yourself!"));

        var groupMember = await dbContext.GroupMembers
            .SingleOrDefaultAsync(x => x.IdChat == request.IdChat && x.IdGroupMember == request.IdBlockedPerson, cancellationToken);
        if (groupMember is null) return Result<bool>.Failure(new NotFoundException("Person is not found in group!"));
        
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.GroupMembers.Remove(groupMember);

        await dbContext.BlockedGroupMembers.AddAsync(new BlockedGroupMember
        {
            IdChat = request.IdChat,
            IdBlockedPerson = request.IdBlockedPerson,
            BlockedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await dbContext.SetNoActiveChatAsync([request.IdBlockedPerson], cancellationToken);
        await dbContext.ChangeUserCountAsync(request.IdChat, -1, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await chatGroupManager.RemoveFromGroupAsync(request.IdBlockedPerson, ChatGroupNames.Group(request.IdChat), cancellationToken);
        await hubContext.Clients.User(request.IdBlockedPerson.ToString()).SendAsync("BlockedIntoGroupChat", cancellationToken);
        
        return Result<bool>.Ok(true);
    }
}