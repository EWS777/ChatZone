using System.Data;
using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Chats.GroupChats.Delete;

public class DeleteGroupChatHandler(
    ChatZoneDbContext dbContext,
    IHubContext<ChatZoneHub> hubContext,
    ChatGroupManager chatGroupManager) : IRequestHandler<DeleteGroupChatRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteGroupChatRequest request, CancellationToken cancellationToken)
    {
        var isAdmin = await dbContext.GroupMembers.AnyAsync(x => x.IdChat == request.IdGroup && x.IdGroupMember == request.IdPerson && x.IsAdmin, cancellationToken);
        if (!isAdmin) return Result<bool>.Failure(new ForbiddenAccessException("You are not an owner of this group!"));
        
        var group = await dbContext.GroupChats.SingleOrDefaultAsync(x => x.IdGroupChat == request.IdGroup, cancellationToken);
        if (group is null) return Result<bool>.Failure(new NotFoundException("Group chat is not found!"));

        var idMembers = await dbContext.GroupMembers
            .Where(x => x.IdChat == request.IdGroup)
            .Select(x => x.IdGroupMember)
            .ToListAsync(cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            await dbContext.Persons
                .Where(x => dbContext.GroupMembers.Any(m => m.IdChat == request.IdGroup && m.IdGroupMember == x.IdPerson))
                .ExecuteUpdateAsync(x => x.SetProperty(p => p.HasActiveChat, false), cancellationToken);

            await dbContext.GroupMembers
                .Where(x => x.IdChat == request.IdGroup)
                .ExecuteDeleteAsync(cancellationToken);
            
            await dbContext.BlockedGroupMembers
                .Where(x => x.IdChat == request.IdGroup)
                .ExecuteDeleteAsync(cancellationToken);
            
            await dbContext.GroupMessages
                .Where(x => x.IdChat == request.IdGroup)
                .ExecuteDeleteAsync(cancellationToken);
            
            await dbContext.GroupChats
                .Where(x => x.IdGroupChat == request.IdGroup)
                .ExecuteDeleteAsync(cancellationToken);
            
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<bool>.Failure(new BackendException());
        }

        var groupName = ChatGroupNames.Group(request.IdGroup);
        await hubContext.Clients.Group(groupName).SendAsync("NotifyDeleteGroup", cancellationToken);
        await chatGroupManager.RemoveFromGroupAsync(idMembers, groupName, cancellationToken);
        return Result<bool>.Ok(true);
    }
}