using ChatZone.Core.Models;
using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.BlockedPersons.Create;

public class CreateBlockedPersonHandler(
    ChatZoneDbContext dbContext,
    IHubContext<ChatZoneHub> hubContext,
    ChatGroupManager chatGroupManager) : IRequestHandler<CreateBlockedPersonRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(CreateBlockedPersonRequest request, CancellationToken cancellationToken)
    {
        if (request.IdPartnerPerson == request.IdPerson) return Result<bool>.Failure(new BadRequestException("You can not block yourself!"));

        var isPartnerExists = await dbContext.Persons.AnyAsync(x => x.IdPerson == request.IdPartnerPerson, cancellationToken);
        if (!isPartnerExists) return Result<bool>.Failure(new NotFoundException("User is not found!"));

        var isCurrentPersonBlocked = await dbContext.BlockedPeoples.AnyAsync(x => x.IdBlockerPerson == request.IdPerson && x.IdBlockedPerson == request.IdPartnerPerson, cancellationToken);
        if (!isCurrentPersonBlocked)
        {
            await dbContext.BlockedPeoples.AddAsync(new BlockedPerson
            {
                IdBlockerPerson = request.IdPerson,
                IdBlockedPerson = request.IdPartnerPerson,
                CreatedAt = DateTimeOffset.UtcNow
            }, cancellationToken);
        }
        
        //Finishin active chat if person have been blocked
        var activeChat = await dbContext.SingleChats.FirstOrDefaultAsync(x => x.FinishedAt == null &&
            ((x.IdFirstPerson == request.IdPerson && x.IdSecondPerson == request.IdPartnerPerson) ||
             (x.IdFirstPerson == request.IdPartnerPerson && x.IdSecondPerson == request.IdPerson)), cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (activeChat is not null)
        {
            var ifChatFinishedByThisRequest = await dbContext.SingleChats
                .Where(x => x.IdSingleChat == activeChat.IdSingleChat && x.FinishedAt == null)
                .ExecuteUpdateAsync(x => x.SetProperty(c => c.FinishedAt, DateTimeOffset.UtcNow), cancellationToken);
            if (ifChatFinishedByThisRequest > 0) await dbContext.SetNoActiveChatAsync([request.IdPerson, request.IdPartnerPerson], cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (activeChat is not null)
        {
            var groupName = ChatGroupNames.Single(activeChat.IdSingleChat);
            await hubContext.Clients.Group(groupName).SendAsync("LeftChat", cancellationToken);
            await chatGroupManager.RemoveFromGroupAsync([request.IdPerson, request.IdPartnerPerson], groupName, cancellationToken);
        }

        return Result<bool>.Ok(true);
    }
}