using System.Data;
using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Core.Models;
using ChatZone.Core.Models.Enums;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using ChatZone.Shared.Security;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Profiles.Delete;

public class DeleteProfileHandler(
    ChatZoneDbContext dbContext,
    IConfiguration configuration,
    IHubContext<ChatZoneHub> hubContext,
    ChatGroupManager chatGroupManager,
    ILogger<DeleteProfileHandler> logger) : IRequestHandler<DeleteProfileRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteProfileRequest request, CancellationToken cancellationToken)
    {
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.IdPerson == request.IdPerson, cancellationToken);
        if (person is null) return Result<bool>.Failure(new NotFoundException("User is not found"));

        var currentHashedPassword = SecurityHelper.GetHashedPasswordWithSalt(request.Password, person.Salt, configuration);
        if (currentHashedPassword != person.Password) return Result<bool>.Failure(new ForbiddenAccessException("Password is not correct!"));
        
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        await dbContext.MatchQueues.Where(x => x.IdPerson == request.IdPerson).ExecuteDeleteAsync(cancellationToken);
        
        var singleChat = await dbContext.SingleChats.SingleOrDefaultAsync(x => (x.IdFirstPerson == request.IdPerson || x.IdSecondPerson == request.IdPerson) && x.FinishedAt == null, cancellationToken);
        var groupMember = await dbContext.GroupMembers.SingleOrDefaultAsync(x => x.IdGroupMember == request.IdPerson, cancellationToken);
        GroupMember? newAdmin = null;
        var isGroupDeleted = false;

        if (singleChat is not null) await dbContext.TryFinishSingleChatAsync(singleChat, cancellationToken);

        if (groupMember != null && groupMember.IsAdmin)
        {
            newAdmin = await dbContext.GroupMembers
                .Where(x => x.IdChat == groupMember.IdChat && x.IdGroupMember != request.IdPerson)
                .OrderBy(x => x.JoinedAt)
                .FirstOrDefaultAsync(cancellationToken);

            // if group is empty, so delete the group
            if (newAdmin is null)
            {
                await dbContext.DeleteGroupChatDataAsync(groupMember.IdChat, cancellationToken);
                isGroupDeleted = true;
            }
        }

        if (groupMember is not null && !isGroupDeleted) await dbContext.RemoveGroupMemberAsync(groupMember, cancellationToken);

        // after removing previous admin we can set new admin in group
        if (newAdmin is not null) newAdmin.IsAdmin = true;

        person.Role = PersonRole.Deleted;
        person.Username = $"del_{person.IdPerson}";
        person.Email = $"deleted_{person.IdPerson}@chatzone.local";
        person.Password = "DELETED";
        person.Salt = "";
        person.RefreshToken = "";
        person.RefreshTokenExp = DateTimeOffset.MinValue;
        
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        chatGroupManager.AbortConnections(request.IdPerson);
        try
        {
            if (singleChat is not null)
            {
                var groupName = ChatGroupNames.Single(singleChat.IdSingleChat);
                await hubContext.Clients.Group(groupName).SendAsync("LeftChat");
                await chatGroupManager.RemoveFromGroupAsync([singleChat.IdFirstPerson, singleChat.IdSecondPerson], groupName);
            }

            if (groupMember is not null)
            {
                var groupName = ChatGroupNames.Group(groupMember.IdChat);

                if (isGroupDeleted) await hubContext.Clients.Group(groupName).SendAsync("NotifyDeleteGroup");
                await chatGroupManager.RemoveFromGroupAsync(request.IdPerson, groupName);

                if (newAdmin is not null) await hubContext.Clients.User(newAdmin.IdGroupMember.ToString()).SendAsync("AdminChanged", true);
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "Profile {IdPerson} was deleted, but notifying the chat failed.", request.IdPerson);
        }
        
        return Result<bool>.Ok(true);
    }
}