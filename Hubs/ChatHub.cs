using FrontOfficeERP.Services;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace FrontOfficeERP.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ChatService _chatService;

        private static readonly ConcurrentDictionary<string, int> _userConnections = new();

        public ChatHub(ChatService chatService)
        {
            _chatService = chatService;
        }

        public async Task JoinChat(int userId)
        {
            if (userId <= 0) return;
            _userConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, "User_" + userId);
            await Clients.All.SendAsync("OnlineUsersUpdated", GetOnlineUserIds());
        }

        public async Task SendMessage(int senderId, int? receiverId, string message, string messageType = "Text", string? fileName = null)
        {
            try
            {
                if (senderId <= 0)
                    throw new HubException("Invalid sender. Please log in again.");

                if (string.IsNullOrWhiteSpace(message) && messageType != "File")
                    throw new HubException("Message cannot be empty.");

                var senderExists = await _chatService.UserExists(senderId);
                if (!senderExists)
                    throw new HubException("Account not found. Please log in again.");

                if (receiverId.HasValue && receiverId.Value > 0)
                {
                    var receiverExists = await _chatService.UserExists(receiverId.Value);
                    if (!receiverExists)
                        throw new HubException("Recipient not found.");
                }

                var formatted = await _chatService.SaveMessageRaw(
                    senderId, receiverId,
                    message ?? "", messageType ?? "Text",
                    messageType == "File" ? message : null, fileName);

                if (receiverId.HasValue && receiverId.Value > 0)
                {
                    await Clients.Group("User_" + receiverId.Value).SendAsync("ReceivePrivateMessage", formatted);
                    await Clients.Group("User_" + receiverId.Value).SendAsync("UnreadCountUpdated", await _chatService.GetUnreadCountAsync(receiverId.Value));
                }
                await Clients.Group("User_" + senderId).SendAsync("ReceivePrivateMessage", formatted);
                if (!receiverId.HasValue || receiverId.Value <= 0)
                {
                    await Clients.All.SendAsync("ReceiveMessage", formatted);
                    // Broadcast unread count to all users for public messages
                    var allCounts = await _chatService.GetAllUnreadCountsAsync();
                    await Clients.All.SendAsync("UnreadCountUpdated", allCounts);
                }
            }
            catch (HubException) { throw; }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatHub] SendMessage ERROR: {ex.GetBaseException().Message}");
                throw new HubException("Server error: " + ex.GetBaseException().Message);
            }
        }

        public override async Task OnConnectedAsync() { await base.OnConnectedAsync(); }
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            _userConnections.TryRemove(Context.ConnectionId, out _);
            await Clients.All.SendAsync("OnlineUsersUpdated", GetOnlineUserIds());
            await base.OnDisconnectedAsync(exception);
        }

        private static List<int> GetOnlineUserIds() => _userConnections.Values.Distinct().ToList();
    }
}
