using BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BLL.Hubs;

[Authorize]
public class ChatHub : Hub
{
    private readonly IMessageService _messageService;

    public ChatHub(IMessageService messageService)
    {
        _messageService = messageService;
    }

    public async Task JoinConversation(string conversationId)
    {
        if (!Guid.TryParse(conversationId, out var parsedId))
            throw new HubException("Invalid conversation ID.");

        if (!int.TryParse(Context.UserIdentifier, out var userId))
            throw new HubException("Invalid user identity.");

        if (!await _messageService.IsParticipantAsync(parsedId, userId))
            throw new HubException("You are not allowed to join this conversation.");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"conv-{parsedId}");
    }

    public async Task LeaveConversation(string conversationId)
        => await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"conv-{conversationId}");
}
