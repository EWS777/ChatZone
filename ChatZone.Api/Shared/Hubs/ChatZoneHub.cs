using System.Collections.Concurrent;
using System.Security.Claims;
using ChatZone.Features.Chats.Common.GetActiveChat;
using ChatZone.Features.Messages.Add;
using ChatZone.Features.Search.Cancel;
using ChatZone.Features.Search.Find;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace ChatZone.Shared.Hubs;

public class ChatZoneHub(IMediator mediator, ChatGroupManager chatGroupManager) : Hub
{
    private static readonly ConcurrentDictionary<string, CancellationTokenSource> _activeSearches = new();

    public async Task SendMessage(int idGroup, string message, bool isSingleChat)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new HubException("Message is required!");
        if (message.Length >= 1025) throw new HubException("Message max length is 1024 characters!");
        var idSender = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (idSender is null) throw new Exception("User does not exist!");

        var createdAt = DateTimeOffset.UtcNow;
        var result = await mediator.Send(new AddMessageRequest
        {
            Message = message,
            IdSender = int.Parse(idSender),
            IdChat = idGroup,
            IsSingleChat = isSingleChat,
            CreatedAt = createdAt
        });
        if (result.IsSuccess) await Clients.Group(ChatGroupNames.For(idGroup, isSingleChat)).SendAsync("Receive", int.Parse(idSender), message, createdAt, result.Value.SenderUsername);
        else throw new HubException(result.Exception.Message);
    }
    
    public override async Task OnConnectedAsync()
    {
        var idPerson = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(idPerson))
        {
            chatGroupManager.AddConnection(int.Parse(idPerson), Context.ConnectionId);

            var groupChatResult = await mediator.Send(new GetActiveChatRequest { IdPerson = int.Parse(idPerson) });
            if (groupChatResult.IsSuccess && groupChatResult.Value.IsSingleChat != null && groupChatResult.Value.IdChat != null)
                await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroupNames.For(groupChatResult.Value.IdChat.Value, groupChatResult.Value.IsSingleChat.Value));
        }
        
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var idPerson = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(idPerson))
        {
            chatGroupManager.RemoveConnection(int.Parse(idPerson), Context.ConnectionId);
            await mediator.Send(new CancelPersonRequest { IdPerson = int.Parse(idPerson) });
        }

        await base.OnDisconnectedAsync(exception);
    }

    //get connectionId and add to database while matching 
    public string GetConnectionId()
    {
        return Context.ConnectionId;
    }

    public async Task AddToGroup(int idGroup)
    {
        var idPerson = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(idPerson)) throw new HubException("User does not exist or not authorized!");

        var activeChat = await mediator.Send(new GetActiveChatRequest { IdPerson = int.Parse(idPerson) });
        if (!activeChat.IsSuccess || activeChat.Value.IsSingleChat != false || activeChat.Value.IdChat != idGroup) throw new HubException("You are not a member of this group!");

        await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroupNames.Group(idGroup));
        await Clients.Caller.SendAsync("ChatCreated");
    }

    public async Task StartSearchSingleChat(FindPersonRequest request)
    {
        var idPerson = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(idPerson)) throw new HubException("User does not exist or not authorized!");

        request.ConnectionId = Context.ConnectionId;
        request.IdPerson = int.Parse(idPerson);

        await Clients.Caller.SendAsync("QueueJoined", Context.ConnectionAborted);
        var result = await mediator.Send(request, Context.ConnectionAborted);
        
        if (!result.IsSuccess) throw new HubException(result.Exception?.Message ?? "An error occurred during search.");
    }
}