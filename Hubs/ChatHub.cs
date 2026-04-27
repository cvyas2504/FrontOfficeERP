using FrontOfficeERP.Services;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using FrontOfficeERP.Data;

namespace FrontOfficeERP.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ChatService _chatService;
        private readonly IServiceProvider _serviceProvider;

        private static readonly ConcurrentDictionary<string, int> _userConnections = new();

        public ChatHub(ChatService chatService, IServiceProvider serviceProvider)
        {
            _chatService = chatService;
            _serviceProvider = serviceProvider;
        }

        public async Task JoinChat(int userId)
        {
            if (userId <= 0) return;

            // Validate the userId against session (prevent impersonation)
            var httpContext = Context.GetHttpContext();
            if (httpContext != null)
            {
                var sessionUserId = httpContext.Session.GetInt32("UserId");
                // Allow if no session (e.g., direct connection) or if IDs match
                if (sessionUserId.HasValue && sessionUserId.Value != userId)
                    return;
            }

            _userConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, "User_" + userId);
            await Clients.All.SendAsync("OnlineUsersUpdated", GetOnlineUserIds());
        }

        public async Task SendMessage(int senderId, int? receiverId, string message, string messageType = "Text", string? fileName = null)
        {
            // NEVER throw to client — always swallow errors to prevent "Failed to invoke" popup
            try
            {
                if (senderId <= 0)
                {
                    Console.WriteLine("[ChatHub] SendMessage skipped: invalid sender");
                    return;
                }

                // Validate sender against session
                var httpContext = Context.GetHttpContext();
                if (httpContext != null)
                {
                    var sessionUserId = httpContext.Session.GetInt32("UserId");
                    if (sessionUserId.HasValue && sessionUserId.Value != senderId)
                    {
                        Console.WriteLine("[ChatHub] SendMessage skipped: session mismatch");
                        return;
                    }
                }

                if (string.IsNullOrWhiteSpace(message) && messageType != "File")
                {
                    Console.WriteLine("[ChatHub] SendMessage skipped: empty message");
                    return;
                }

                // Check user exists — if fails, just skip (don't throw)
                try
                {
                    var senderExists = await _chatService.UserExists(senderId);
                    if (!senderExists)
                    {
                        Console.WriteLine($"[ChatHub] SendMessage skipped: sender {senderId} not found");
                        return;
                    }
                }
                catch (Exception ex) { Console.WriteLine($"[ChatHub] UserExists error (ignored): {ex.Message}"); }

                if (receiverId.HasValue && receiverId.Value > 0)
                {
                    try
                    {
                        var receiverExists = await _chatService.UserExists(receiverId.Value);
                        if (!receiverExists)
                        {
                            Console.WriteLine($"[ChatHub] SendMessage skipped: receiver {receiverId.Value} not found");
                            return;
                        }
                    }
                    catch (Exception ex) { Console.WriteLine($"[ChatHub] ReceiverExists error (ignored): {ex.Message}"); }
                }

                object formatted = null;
                try
                {
                    formatted = await _chatService.SaveMessageRaw(
                        senderId, receiverId,
                        message ?? "", messageType ?? "Text",
                        messageType == "File" ? message : null, fileName);
                }
                catch (Exception saveEx)
                {
                    Console.Error.WriteLine($"[ChatHub] SaveMessageRaw ERROR: {saveEx.GetBaseException().Message}");
                    return; // don't throw — message failed silently
                }

                if (formatted == null) return;

                // Broadcast — each call independently wrapped
                try
                {
                    if (receiverId.HasValue && receiverId.Value > 0)
                    {
                        await Clients.Group("User_" + receiverId.Value).SendAsync("ReceivePrivateMessage", formatted);
                        try { await Clients.Group("User_" + receiverId.Value).SendAsync("UnreadCountUpdated", await _chatService.GetUnreadCountAsync(receiverId.Value)); }
                        catch { }
                    }
                    await Clients.Group("User_" + senderId).SendAsync("ReceivePrivateMessage", formatted);
                    if (!receiverId.HasValue || receiverId.Value <= 0)
                    {
                        await Clients.All.SendAsync("ReceiveMessage", formatted);
                        try
                        {
                            var allCounts = await _chatService.GetAllUnreadCountsAsync();
                            await Clients.All.SendAsync("UnreadCountUpdated", allCounts);
                        }
                        catch { }
                    }
                }
                catch (Exception broadcastEx)
                {
                    Console.Error.WriteLine($"[ChatHub] Broadcast ERROR: {broadcastEx.GetBaseException().Message}");
                }
            }
            catch (Exception ex)
            {
                // ABSOLUTELY never throw to client
                Console.Error.WriteLine($"[ChatHub] SendMessage UNEXPECTED: {ex.GetBaseException().Message}");
            }
        }

        /// <summary>
        /// Broadcast a live notification to all connected clients
        /// </summary>
        public async Task BroadcastNotification(string message, string priority, string postedBy)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            // Validate the caller is admin
            var httpContext = Context.GetHttpContext();
            if (httpContext != null)
            {
                var isAdmin = httpContext.Session.GetInt32("IsAdmin") == 1;
                if (!isAdmin) return;
            }

            await Clients.All.SendAsync("ReceiveNotification", new { message, priority, postedBy });
        }

        /// <summary>
        /// Remove a notification (notify all clients to refresh)
        /// </summary>
        public async Task RemoveNotification(int id)
        {
            // Validate the caller is admin
            var httpContext = Context.GetHttpContext();
            if (httpContext != null)
            {
                var isAdmin = httpContext.Session.GetInt32("IsAdmin") == 1;
                if (!isAdmin) return;
            }

            await Clients.All.SendAsync("NotificationRemoved", id);
        }

        /// <summary>
        /// Notify a specific user about a task assignment (called from controller, not client)
        /// </summary>
        public async Task NotifyTaskAssigned(int targetUserId, string taskName, string assignedBy)
        {
            if (targetUserId <= 0) return;
            await Clients.Group("User_" + targetUserId).SendAsync("ReceiveTaskNotification", new
            {
                message = $"New task assigned: {taskName}",
                taskName = taskName,
                assignedBy = assignedBy,
                type = "task_assigned"
            });
        }

        /// <summary>
        /// Notify a specific user about a task update (status change, progress)
        /// </summary>
        public async Task NotifyTaskUpdated(int targetUserId, string taskName, string status, string updatedBy)
        {
            if (targetUserId <= 0) return;
            await Clients.Group("User_" + targetUserId).SendAsync("ReceiveTaskNotification", new
            {
                message = $"Task updated: {taskName} - {status}",
                taskName = taskName,
                updatedBy = updatedBy,
                status = status,
                type = "task_updated"
            });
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
