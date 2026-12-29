using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.GroupMembers.LeaveGroup;

public class LeaveGroupHandler(
    ChatZoneDbContext dbContext,
    ChatGroupManager chatGroupManager) : IRequestHandler<LeaveGroupRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(LeaveGroupRequest request, CancellationToken cancellationToken)
    {
        var groupMember = await dbContext.GroupMembers
            .SingleOrDefaultAsync(x => x.IdChat == request.IdChat && x.IdGroupMember == request.IdPerson, cancellationToken);
        if (groupMember is null) return Result<bool>.Failure(new NotFoundException("You are not a member of this group!"));
        
        if (groupMember.IsAdmin) return Result<bool>.Failure(new ForbiddenAccessException("You are an admin: assign a new admin or delete the group before leaving!"));

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.GroupMembers.Remove(groupMember);
        await dbContext.SaveChangesAsync(cancellationToken);
        await dbContext.SetNoActiveChatAsync([request.IdPerson], cancellationToken);
        await dbContext.ChangeUserCountAsync(request.IdChat, -1, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await chatGroupManager.RemoveFromGroupAsync(request.IdPerson, ChatGroupNames.Group(request.IdChat), cancellationToken);
        return Result<bool>.Ok(true);
    }
}