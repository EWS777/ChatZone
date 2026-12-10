using ChatZone.Core.Models;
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
        if (activeChat is not null) activeChat.FinishedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        if (activeChat is not null)
        {
            var groupName = ChatGroupNames.Single(activeChat.IdSingleChat);
            await hubContext.Clients.Group(groupName).SendAsync("LeftChat", cancellationToken);
            await chatGroupManager.RemoveFromGroupAsync([request.IdPerson, request.IdPartnerPerson], groupName, cancellationToken);
        }

        return Result<bool>.Ok(true);
    }
}