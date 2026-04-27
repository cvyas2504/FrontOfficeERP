using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Services;
using FrontOfficeERP.Models;
using FrontOfficeERP.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace FrontOfficeERP.Controllers
{
    public class TaskNotificationController : Controller
    {
        private readonly TaskNotificationService _notifService;
        private readonly AuthService _authService;
        private readonly IHubContext<ChatHub> _hubContext;

        public TaskNotificationController(
            TaskNotificationService notifService,
            AuthService authService,
            IHubContext<ChatHub> hubContext)
        {
            _notifService = notifService;
            _authService = authService;
            _hubContext = hubContext;
        }

        // GET: /TaskNotification - View all notifications
        public async Task<IActionResult> Index()
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return RedirectToAction("Login", "Account");

            var notifications = await _notifService.GetUserNotificationsAsync(userId, 1, 50);
            return View(notifications);
        }

        // GET: /TaskNotification/GetUserNotifications (used by Task Details page)
        [HttpGet]
        public async Task<IActionResult> GetUserNotifications()
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new List<object>());

            var notifications = await _notifService.GetUserNotificationsAsync(userId, 1, 20);
            return Json(notifications.Select(n => new
            {
                id = n.Id,
                title = n.Title,
                description = n.Description,
                notificationType = n.NotificationType,
                priority = n.Priority,
                module = n.Module,
                actionUrl = n.ActionUrl,
                dueDate = n.DueDate,
                isRead = n.IsRead,
                createdAt = n.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                createdBy = n.CreatedByName
            }));
        }

        // GET: /TaskNotification/GetUnreadCount
        [HttpGet]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(0);
            var count = await _notifService.GetUnreadCountAsync(userId);
            return Json(count);
        }

        // GET: /TaskNotification/GetRecent?count=10
        [HttpGet]
        public async Task<IActionResult> GetRecent(int count = 10)
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new List<object>());

            var notifications = await _notifService.GetUnreadAsync(userId);
            return Json(notifications.Select(n => new
            {
                id = n.Id,
                title = n.Title,
                description = n.Description,
                notificationType = n.NotificationType,
                priority = n.Priority,
                module = n.Module,
                actionUrl = n.ActionUrl,
                dueDate = n.DueDate,
                isRead = n.IsRead,
                createdAt = n.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                createdBy = n.CreatedByName
            }));
        }

        // GET: /TaskNotification/GetAll?page=1&pageSize=20
        [HttpGet]
        public async Task<IActionResult> GetAll(int page = 1, int pageSize = 20)
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new { notifications = new List<object>(), total = 0 });

            var notifications = await _notifService.GetUserNotificationsAsync(userId, page, pageSize);
            var unreadCount = await _notifService.GetUnreadCountAsync(userId);

            return Json(new
            {
                notifications = notifications.Select(n => new
                {
                    id = n.Id,
                    title = n.Title,
                    description = n.Description,
                    notificationType = n.NotificationType,
                    priority = n.Priority,
                    module = n.Module,
                    actionUrl = n.ActionUrl,
                    dueDate = n.DueDate,
                    isRead = n.IsRead,
                    createdAt = n.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    createdBy = n.CreatedByName
                }),
                total = notifications.Count,
                unreadCount = unreadCount
            });
        }

        // POST: /TaskNotification/MarkAsRead/5
        [HttpPost]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new { success = false });

            await _notifService.MarkAsReadAsync(id, userId);

            var unreadCount = await _notifService.GetUnreadCountAsync(userId);
            await _hubContext.Clients.Group("User_" + userId).SendAsync("ReceiveTaskNotifCount", unreadCount);

            return Json(new { success = true, unreadCount });
        }

        // POST: /TaskNotification/MarkAllAsRead
        [HttpPost]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new { success = false });

            await _notifService.MarkAllAsReadAsync(userId);
            await _hubContext.Clients.Group("User_" + userId).SendAsync("ReceiveTaskNotifCount", 0);

            return Json(new { success = true });
        }

        // DELETE: /TaskNotification/Delete/5
        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new { success = false });

            await _notifService.DeleteAsync(id, userId);
            return Json(new { success = true });
        }

        // POST: /TaskNotification/Send
        [HttpPost]
        public async Task<IActionResult> Send([FromBody] SendNotifRequest request)
        {
            var senderId = _authService.GetCurrentUserId();
            if (senderId <= 0) return Json(new { success = false, message = "Not logged in" });

            // FIX: Don't access non-existent properties on ApplicationUser
            var senderName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username") ?? "Admin";

            var notif = await _notifService.NotifyTaskAssignedAsync(
                assignedToUserId: request.AssignedToUserId,
                assignedToName: request.AssignedToName ?? "User",
                createdByUserId: senderId,
                createdByName: senderName,
                title: request.Title,
                description: request.Description ?? "",
                module: request.Module ?? "General",
                actionUrl: request.ActionUrl ?? "",
                dueDate: request.DueDate,
                priority: request.Priority ?? "Medium"
            );

            // Send real-time notification via SignalR
            await _hubContext.Clients.Group("User_" + request.AssignedToUserId)
                .SendAsync("ReceiveTaskNotification", new
                {
                    id = notif.Id,
                    title = notif.Title,
                    description = notif.Description,
                    notificationType = notif.NotificationType,
                    priority = notif.Priority,
                    actionUrl = notif.ActionUrl,
                    createdBy = senderName,
                    createdAt = notif.CreatedAt.ToString("yyyy-MM-dd HH:mm")
                });

            return Json(new { success = true, notificationId = notif.Id });
        }

        // POST: /TaskNotification/Broadcast (admin only)
        [HttpPost]
        public async Task<IActionResult> Broadcast([FromBody] BroadcastNotifRequest request)
        {
            var userId = _authService.GetCurrentUserId();
            if (userId <= 0) return Json(new { success = false, message = "Not logged in" });

            var senderName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username") ?? "Admin";

            await _hubContext.Clients.All.SendAsync("ReceiveTaskNotification", new
            {
                title = request.Title,
                description = request.Description ?? "",
                notificationType = "Broadcast",
                priority = request.Priority ?? "High",
                module = request.Module ?? "System",
                actionUrl = request.ActionUrl ?? "",
                createdBy = senderName,
                createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
            });

            return Json(new { success = true });
        }
    }

    // Request Models
    public class SendNotifRequest
    {
        public int AssignedToUserId { get; set; }
        public string? AssignedToName { get; set; }
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string? Priority { get; set; }
        public string? Module { get; set; }
        public string? ActionUrl { get; set; }
        public DateTime? DueDate { get; set; }
    }

    public class BroadcastNotifRequest
    {
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string? Priority { get; set; }
        public string? Module { get; set; }
        public string? ActionUrl { get; set; }
    }
}
