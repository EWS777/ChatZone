using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.GroupMembers.ChangeAdmin;

public class ChangeAdminHandler(
    ChatZoneDbContext dbContext,
    IHubContext<ChatZoneHub> hubContext) : IRequestHandler<ChangeAdminRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(ChangeAdminRequest request, CancellationToken cancellationToken)
    {
        if (request.IdNewAdminPerson == request.IdPerson) return Result<bool>.Failure(new ForbiddenAccessException("You are an admin already!"));

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        
        var removeOldAdmin = await dbContext.GroupMembers
            .Where(x => x.IdChat == request.IdGroup && x.IdGroupMember == request.IdPerson && x.IsAdmin)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAdmin, false), cancellationToken);
        if (removeOldAdmin == 0) return Result<bool>.Failure(new ForbiddenAccessException("You are not an admin of this group!"));
        
        var setNewAdmin = await dbContext.GroupMembers
            .Where(x => x.IdChat == request.IdGroup && x.IdGroupMember == request.IdNewAdminPerson)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAdmin, true), cancellationToken);
        if (setNewAdmin == 0) return Result<bool>.Failure(new NotFoundException("Person is not found in group!"));

        await transaction.CommitAsync(cancellationToken);

        await hubContext.Clients.User(request.IdPerson.ToString()).SendAsync("AdminChanged", false, cancellationToken);
        await hubContext.Clients.User(request.IdNewAdminPerson.ToString()).SendAsync("AdminChanged", true, cancellationToken);
        
        return Result<bool>.Ok(true);
    }
}