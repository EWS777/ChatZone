using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Chats.SingleChats.Finish;

public class FinishSingleChatHandler(
    ChatZoneDbContext dbContext,
    IHubContext<ChatZoneHub> hubContext,
    ChatGroupManager chatGroupManager) : IRequestHandler<FinishSingleChatRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(FinishSingleChatRequest request, CancellationToken cancellationToken)
    {
        var singleChat = await dbContext.SingleChats.FirstOrDefaultAsync(x => x.IdSingleChat == request.IdChat && (x.IdFirstPerson == request.IdPerson || x.IdSecondPerson == request.IdPerson) && x.FinishedAt == null, cancellationToken);
        if (singleChat is null) return Result<bool>.Failure(new NotFoundException("Active chat is not found or you don't have access!"));
        
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        
        var ifChatFinishedByThisRequest = await dbContext.SingleChats
            .Where(x => x.IdSingleChat == request.IdChat && x.FinishedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(c => c.FinishedAt, DateTimeOffset.UtcNow), cancellationToken);
        if (ifChatFinishedByThisRequest == 0) return Result<bool>.Failure(new NotFoundException("Active chat is not found or you don't have access!"));
        
        await dbContext.SetNoActiveChatAsync([singleChat.IdFirstPerson, singleChat.IdSecondPerson], cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        
        var groupName = ChatGroupNames.Single(request.IdChat);
        await hubContext.Clients.Group(groupName).SendAsync("LeftChat", cancellationToken);
        await chatGroupManager.RemoveFromGroupAsync([singleChat.IdFirstPerson, singleChat.IdSecondPerson], groupName, cancellationToken);
        return Result<bool>.Ok(true);
    }
}