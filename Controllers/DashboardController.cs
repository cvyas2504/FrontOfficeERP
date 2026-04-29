using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Filters
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class AuthorizeAttribute : Attribute, IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
            var session = context.HttpContext.Session;
            var userId = session.GetInt32("UserId");
            if (!userId.HasValue)
            {
                context.Result = new RedirectToActionResult("Login", "Account", null);
            }
        }
        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}

namespace FrontOfficeERP.Controllers
{
    using AuthorizeAttribute = FrontOfficeERP.Filters.AuthorizeAttribute;

    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public DashboardController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        [Authorize]
        public async Task<IActionResult> Index()
        {
            var vm = new FrontOfficeERP.Models.DashboardViewModel
            {
                TotalEmployees = await _context.Employees.CountAsync(),
                ActiveEmployees = await _context.Employees.CountAsync(e => e.IsActive),
                InactiveEmployees = await _context.Employees.CountAsync(e => !e.IsActive),
                TotalTasks = await _context.TaskAssignments.CountAsync(),
                PendingTasks = await _context.TaskAssignments.CountAsync(t => t.Status == "Pending"),
                InProgressTasks = await _context.TaskAssignments.CountAsync(t => t.Status == "InProgress"),
                CompletedTasks = await _context.TaskAssignments.CountAsync(t => t.Status == "Completed"),
                OverdueTasks = await _context.TaskAssignments.CountAsync(t => t.Status == "Overdue"),
                TotalUsers = await _context.Users.CountAsync(u => u.IsActive),
                TodayDutyCount = await _context.DutyRosters.CountAsync(d => d.RosterDate == DateTime.Today && d.Status == "Working"),
                RecentTasks = await _context.TaskAssignments
                    .Include(t => t.Employee)
                    .Include(t => t.TaskMaster)
                    .OrderByDescending(t => t.CreatedAt)
                    .Take(10)
                    .ToListAsync(),
                TodayRoster = await _context.DutyRosters
                    .Include(d => d.Employee)
                    .Include(d => d.DutyShift)
                    .Where(d => d.RosterDate == DateTime.Today)
                    .OrderBy(d => d.Employee.FullName)
                    .Take(20)
                    .ToListAsync()
            };

            var modList = _authService.GetAccessibleModules();
            ViewData["IsAdmin"] = _authService.IsAdmin();
            ViewData["AccessibleModules"] = modList;
            return View(vm);
        }

        // ==================== LIVE NOTIFICATION APIs ====================

        // GET: Get recent active notifications
        [HttpGet]
        public async Task<IActionResult> GetNotifications()
        {
            var notifications = await _context.LiveNotifications
                .Where(n => n.IsActive)
                .OrderByDescending(n => n.CreatedAt)
                .Take(50)
                .ToListAsync();
            return Json(notifications.Select(n => new
            {
                n.Id,
                n.Message,
                n.Priority,
                n.PostedBy,
                createdAt = n.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
            }));
        }

        // POST: Broadcast new notification (admin or granted user)
        [HttpPost]
        public async Task<IActionResult> BroadcastNotification([FromBody] BroadcastNotificationRequest? request)
        {
            try
            {
                if (!_authService.IsAdmin() && !_authService.HasModuleAccess("BroadcastNotification"))
                    return Json(new { success = false, message = "Access denied. You need Broadcast Notification permission." });

                if (request == null || string.IsNullOrWhiteSpace(request.Message))
                    return Json(new { success = false, message = "Message is required." });

                if (request.Message.Length > 1000)
                    return Json(new { success = false, message = "Message too long (max 1000 characters)." });

                var notification = new LiveNotification
                {
                    Message = request.Message.Trim(),
                    Priority = request.Priority ?? "info",
                    PostedBy = HttpContext.Session.GetString("EmployeeName") ?? HttpContext.Session.GetString("Username") ?? "Admin",
                    CreatedAt = DateTime.Now,
                    IsActive = true,
                    ExpiresAt = request.ExpiryMinutes.HasValue
                        ? DateTime.Now.AddMinutes(request.ExpiryMinutes.Value)
                        : null
                };

                _context.LiveNotifications.Add(notification);
                await _context.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    message = "Notification broadcast!",
                    notification = new
                    {
                        notification.Id,
                        notification.Message,
                        notification.Priority,
                        notification.PostedBy,
                        createdAt = notification.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        // POST: Delete/deactivate a notification (admin or granted user)
        [HttpPost]
        public async Task<IActionResult> DeleteNotification(int id)
        {
            if (!_authService.IsAdmin() && !_authService.HasModuleAccess("BroadcastNotification"))
                return Json(new { success = false, message = "Access denied." });

            var notification = await _context.LiveNotifications.FindAsync(id);
            if (notification != null)
            {
                notification.IsActive = false;
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Notification removed." });
            }
            return Json(new { success = false, message = "Notification not found." });
        }

        // POST: Clear all notifications (admin or granted user)
        [HttpPost]
        public async Task<IActionResult> ClearAllNotifications()
        {
            if (!_authService.IsAdmin() && !_authService.HasModuleAccess("BroadcastNotification"))
                return Json(new { success = false, message = "Access denied." });

            await _context.LiveNotifications
                .Where(n => n.IsActive)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsActive, false));

            return Json(new { success = true, message = "All notifications cleared." });
        }
    }

    public class BroadcastNotificationRequest
    {
        public string Message { get; set; } = "";
        public string? Priority { get; set; } = "info";
        public int? ExpiryMinutes { get; set; }
    }
}
