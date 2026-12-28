using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Core.Models.Enums;
using ChatZone.Features.Chats.Common.GetActiveChat;
using ChatZone.Features.Chats.GroupChats.Delete;
using ChatZone.Features.Chats.SingleChats.Finish;
using ChatZone.Features.GroupMembers.ChangeAdmin;
using ChatZone.Features.GroupMembers.LeaveGroup;
using ChatZone.Features.Search.Cancel;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using ChatZone.Shared.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Profiles.Delete;

public class DeleteProfileHandler(
    ChatZoneDbContext dbContext,
    IConfiguration configuration,
    IMediator mediator,
    ChatGroupManager chatGroupManager) : IRequestHandler<DeleteProfileRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteProfileRequest request, CancellationToken cancellationToken)
    {
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.IdPerson == request.IdPerson, cancellationToken);
        if (person is null) return Result<bool>.Failure(new NotFoundException("User is not found"));

        var currentHashedPassword = SecurityHelper.GetHashedPasswordWithSalt(request.Password, person.Salt, configuration);
        if (currentHashedPassword != person.Password) return Result<bool>.Failure(new ForbiddenAccessException("Password is not correct!"));
        
        var leaveResult = await LeaveActiveChat(request.IdPerson, cancellationToken);
        if (!leaveResult.IsSuccess) return leaveResult;

        person.Role = PersonRole.Deleted;
        person.Username = $"del_{person.IdPerson}";
        person.Email = $"deleted_{person.IdPerson}@chatzone.local";
        person.Password = "DELETED";
        person.Salt = "";
        person.RefreshToken = "";
        person.RefreshTokenExp = DateTimeOffset.MinValue;
        
        await dbContext.SaveChangesAsync(cancellationToken);
        chatGroupManager.AbortConnections(request.IdPerson);
        
        return Result<bool>.Ok(true);
    }
    
    private async Task<Result<bool>> LeaveActiveChat(int idPerson, CancellationToken cancellationToken)
    {
        await mediator.Send(new CancelPersonRequest { IdPerson = idPerson }, cancellationToken);

        var activeChat = await mediator.Send(new GetActiveChatRequest { IdPerson = idPerson }, cancellationToken);
        if (!activeChat.IsSuccess) return Result<bool>.Failure(activeChat.Exception);
        if (activeChat.Value.IdChat is not { } idChat) return Result<bool>.Ok(true);

        if (activeChat.Value.IsSingleChat == true)
            return await mediator.Send(new FinishSingleChatRequest { IdChat = idChat, IdPerson = idPerson }, cancellationToken);

        var isAdmin = await dbContext.GroupMembers.AnyAsync(x => x.IdChat == idChat && x.IdGroupMember == idPerson && x.IsAdmin, cancellationToken);
        if (isAdmin)
        {
            // set new admin who has the longest time
            var idNewAdmin = await dbContext.GroupMembers
                .Where(x => x.IdChat == idChat && x.IdGroupMember != idPerson)
                .OrderBy(x => x.JoinedAt)
                .Select(x => (int?)x.IdGroupMember)
                .FirstOrDefaultAsync(cancellationToken);

            if (idNewAdmin is null) return await mediator.Send(new DeleteGroupChatRequest { IdGroup = idChat, IdPerson = idPerson }, cancellationToken);

            var changeAdminResult = await mediator.Send(new ChangeAdminRequest
            {
                IdPerson = idPerson,
                IdNewAdminPerson = idNewAdmin.Value,
                IdGroup = idChat
            }, cancellationToken);
            if (!changeAdminResult.IsSuccess) return changeAdminResult;
        }

        return await mediator.Send(new LeaveGroupRequest { IdPerson = idPerson, IdChat = idChat }, cancellationToken);
    }
}