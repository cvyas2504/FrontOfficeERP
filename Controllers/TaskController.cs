using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using FrontOfficeERP.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace FrontOfficeERP.Controllers
{
    public class TaskController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;
        private readonly TaskNotificationService _taskNotifService;
        private readonly IHubContext<ChatHub> _hubContext;

        public TaskController(
            ApplicationDbContext context,
            AuthService authService,
            TaskNotificationService taskNotifService,
            IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _authService = authService;
            _taskNotifService = taskNotifService;
            _hubContext = hubContext;
        }

        // =============================================
        // TASK LIST (INDEX)
        // =============================================
        public async Task<IActionResult> Index(string statusFilter = "all")
        {
            if (_authService.GetCurrentUserId() <= 0)
                return RedirectToAction("Login", "Account");

            var tasks = _context.TaskAssignments
                .Include(t => t.Employee)
                .Include(t => t.TaskMaster)
                .Include(t => t.AssignedByUser)
                .AsQueryable();

            if (statusFilter != "all")
                tasks = tasks.Where(t => t.Status == statusFilter);

            var taskList = await tasks.OrderByDescending(t => t.CreatedAt).ToListAsync();

            // Auto-update overdue tasks
            var overdue = taskList.Where(t => t.DueDate < DateTime.Today
                && t.Status != "Completed" && t.Status != "Overdue");
            foreach (var t in overdue)
                t.Status = "Overdue";
            if (overdue.Any()) await _context.SaveChangesAsync();

            ViewBag.TaskMasters = await _context.TaskMasters
                .Where(tm => tm.IsActive).ToListAsync();
            ViewBag.Employees = await _context.Employees
                .Where(e => e.IsActive).ToListAsync();
            ViewBag.StatusFilter = statusFilter;

            ViewBag.CanCreate = await _authService.HasModuleAccessAsync("Task", "Create");
            ViewBag.CanEdit = await _authService.HasModuleAccessAsync("Task", "Edit");
            ViewBag.CanDelete = await _authService.HasModuleAccessAsync("Task", "Delete");
            ViewBag.IsAdmin = _authService.IsAdmin();

            return View(taskList);
        }

        // =============================================
        // ASSIGN TASK (creates notification)
        // =============================================
        [HttpPost]
        public async Task<IActionResult> AssignTask(TaskAssignment assignment)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return RedirectToAction("Login", "Account");

            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Create"))
                return Json(new { success = false, message = "Access denied." });

            assignment.AssignedBy = _authService.GetCurrentUserId();
            assignment.AssignedDate = DateTime.Now;
            assignment.Status = "Pending";
            assignment.Progress = 0;
            assignment.CreatedAt = DateTime.Now;
            assignment.UpdatedAt = DateTime.Now;
            _context.TaskAssignments.Add(assignment);
            await _context.SaveChangesAsync();

            // Load task master name
            var taskName = "Task #" + assignment.Id;
            if (assignment.TaskMasterId > 0)
            {
                var tm = await _context.TaskMasters.FindAsync(assignment.TaskMasterId);
                if (tm != null) taskName = tm.TaskName;
            }

            var assignedByName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username") ?? "Admin";

            // Get assigned-to name from Employee table
            var assignedToName = "User";
            if (assignment.EmployeeId > 0)
            {
                var emp = await _context.Employees.FindAsync(assignment.EmployeeId);
                if (emp != null) assignedToName = emp.FullName;
            }

            // ---- DATABASE NOTIFICATION ----
            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.EmployeeId == assignment.EmployeeId);
                if (user != null)
                {
                    await _taskNotifService.NotifyTaskAssignedAsync(
                        assignedToUserId: user.Id,
                        assignedToName: assignedToName,
                        createdByUserId: assignment.AssignedBy ?? 0,
                        createdByName: assignedByName,
                        title: taskName,
                        description: assignedByName + " assigned task to you for " + taskName,
                        module: "Task",
                        actionUrl: "/Task/Details/" + assignment.Id,
                        dueDate: assignment.DueDate,
                        priority: "Medium"
                    );
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TaskController] DB notification failed: " + ex.Message);
            }

            // ---- SIGNALR REAL-TIME NOTIFICATION ----
            try
            {
                if (assignment.EmployeeId > 0)
                {
                    var user = await _context.Users
                        .FirstOrDefaultAsync(u => u.EmployeeId == assignment.EmployeeId);
                    if (user != null)
                    {
                        await _hubContext.Clients.Group("User_" + user.Id)
                            .SendAsync("ReceiveTaskNotification", new
                            {
                                message = assignedByName + " assigned task to " + assignedToName + " for " + taskName,
                                taskName = taskName,
                                assignedBy = assignedByName,
                                assignedTo = assignedToName,
                                type = "task_assigned",
                                taskId = assignment.Id,
                                url = "/Task/Details/" + assignment.Id
                            });
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TaskController] SignalR notification failed: " + ex.Message);
            }

            TempData["Success"] = "Task assigned successfully!";
            return RedirectToAction("Index");
        }

        // =============================================
        // TASK DETAILS (with replies loaded via raw SQL)
        // =============================================
        public async Task<IActionResult> Details(int id)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return RedirectToAction("Login", "Account");

            var task = await _context.TaskAssignments
                .Include(t => t.Employee)
                .Include(t => t.TaskMaster)
                .Include(t => t.AssignedByUser)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (task == null) return NotFound();

            ViewBag.CanEdit = _authService.IsAdmin()
                || await _authService.HasModuleAccessAsync("Task", "Edit");

            return View(task);
        }

        // =============================================
        // UPDATE PROGRESS + STATUS
        // =============================================
        [HttpPost]
        public async Task<IActionResult> UpdateProgress(int id, int progress, string status, string remarks)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return Json(new { success = false, message = "Not logged in." });

            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            var task = await _context.TaskAssignments
                .Include(t => t.TaskMaster)
                .Include(t => t.Employee)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (task == null)
                return NotFound();

            task.Progress = Math.Min(100, Math.Max(0, progress));
            task.Status = status;
            task.Remarks = remarks;
            task.UpdatedAt = DateTime.Now;

            if (task.Progress == 100) task.Status = "Completed";

            await _context.SaveChangesAsync();

            var currentUserId = _authService.GetCurrentUserId();
            var updatedByName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username") ?? "User";
            var taskName = task.TaskMaster != null ? task.TaskMaster.TaskName : "Task #" + task.Id;

            // Notify assigned user when task is updated by someone else
            try
            {
                if (task.EmployeeId > 0)
                {
                    var user = await _context.Users
                        .FirstOrDefaultAsync(u => u.EmployeeId == task.EmployeeId);
                    if (user != null && task.AssignedBy != currentUserId)
                    {
                        await _hubContext.Clients.Group("User_" + user.Id)
                            .SendAsync("ReceiveTaskNotification", new
                            {
                                message = "Task updated: " + taskName + " - " + status,
                                taskName = taskName,
                                updatedBy = updatedByName,
                                status = status,
                                type = "task_updated",
                                taskId = task.Id
                            });
                    }
                }

                // Notify assigner when task is COMPLETED
                if (status == "Completed" && task.AssignedBy.HasValue
                    && task.AssignedBy != currentUserId)
                {
                    var completedByName = task.Employee != null
                        ? task.Employee.FullName : "User";

                    // DB notification to assigner
                    await _taskNotifService.NotifyTaskCompletedAsync(
                        assignedToUserId: task.AssignedBy.Value,
                        assignedToName: updatedByName,
                        completedByUserId: currentUserId,
                        completedByName: completedByName,
                        title: taskName,
                        actionUrl: "/Task/Details/" + task.Id
                    );

                    // SignalR real-time push to assigner
                    await _hubContext.Clients.Group("User_" + task.AssignedBy.Value)
                        .SendAsync("ReceiveTaskNotification", new
                        {
                            message = "Task completed: " + taskName + " by " + completedByName,
                            taskName = taskName,
                            completedBy = completedByName,
                            status = "Completed",
                            type = "task_completed",
                            taskId = task.Id,
                            url = "/Task/Details/" + task.Id
                        });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TaskController] Notification error: " + ex.Message);
            }

            return Json(new { success = true });
        }

        // =============================================
        // REPLY TO TASK (with work update)
        // =============================================
        [HttpPost]
        public async Task<IActionResult> ReplyTask(int taskAssignmentId, string replyText, string status, int progress)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return Json(new { success = false, message = "Not logged in." });

            var task = await _context.TaskAssignments
                .Include(t => t.TaskMaster)
                .Include(t => t.Employee)
                .FirstOrDefaultAsync(t => t.Id == taskAssignmentId);

            if (task == null)
                return Json(new { success = false, message = "Task not found." });

            var currentUserId = _authService.GetCurrentUserId();
            var replierName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username") ?? "User";
            var replierUsername = HttpContext.Session.GetString("Username") ?? "";
            var safeText = (replyText ?? "").Replace("'", "''");
            var safeName = replierName.Replace("'", "''");
            var safeUname = replierUsername.Replace("'", "''");
            var safeStatus = (status ?? "InProgress").Replace("'", "''");

            // Method 1: ExecuteSqlRawAsync (simplest, works on SQL Server)
            bool replySaved = false;
            try
            {
                var sql = "INSERT INTO TaskReplies (TaskAssignmentId, ReplyByUserId, ReplyByName, ReplyByUsername, ReplyText, StatusAtTime, ProgressAtTime, CreatedAt) "
                    + "VALUES (" + taskAssignmentId + ", " + currentUserId + ", '" + safeName + "', '" + safeUname + "', '" + safeText + "', '" + safeStatus + "', " + progress + ", GETDATE())";
                await _context.Database.ExecuteSqlRawAsync(sql);
                replySaved = true;
            }
            catch (Exception ex1)
            {
                Console.WriteLine("[TaskController] Reply Method1 ExecuteSqlRaw failed: " + ex1.Message);

                // Method 2: Try using formattable SQL
                try
                {
                    await _context.Database.ExecuteSqlRawAsync(
                        "INSERT INTO TaskReplies (TaskAssignmentId, ReplyByUserId, ReplyByName, ReplyUsername, ReplyText, StatusAtTime, ProgressAtTime, CreatedAt) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, GETDATE())",
                        taskAssignmentId, currentUserId, safeName, safeUname, safeText, safeStatus, progress);
                    replySaved = true;
                }
                catch (Exception ex2)
                {
                    Console.WriteLine("[TaskController] Reply Method2 formattable failed: " + ex2.Message);
                }
            }

            // Method 3: Try saving reply text into task Remarks as last resort
            if (!replySaved)
            {
                try
                {
                    var existingRemarks = task.Remarks ?? "";
                    var newRemark = "[" + DateTime.Now.ToString("dd-MMM-yyyy hh:mm tt") + "] " + replierName + ": " + replyText;
                    task.Remarks = string.IsNullOrEmpty(existingRemarks) ? newRemark : existingRemarks + "\n" + newRemark;
                    await _context.SaveChangesAsync();
                    replySaved = true;
                }
                catch (Exception ex3)
                {
                    Console.WriteLine("[TaskController] Reply Method3 Remarks fallback failed: " + ex3.Message);
                    return Json(new { success = false, message = "Failed to save reply. Table TaskReplies may not exist. Run: SQL/Create_TaskReplies.sql" });
                }
            }

            // Update task progress/status from the reply
            if (!string.IsNullOrEmpty(status))
                task.Status = status;
            if (progress >= 0 && progress <= 100)
                task.Progress = progress;
            task.UpdatedAt = DateTime.Now;

            // Auto-complete if progress is 100
            if (task.Progress == 100 && task.Status != "Completed")
                task.Status = "Completed";

            await _context.SaveChangesAsync();

            var taskName = task.TaskMaster != null ? task.TaskMaster.TaskName : "Task #" + task.Id;

            // ---- Notify the ASSIGNER about the reply ----
            try
            {
                if (task.AssignedBy.HasValue && task.AssignedBy != currentUserId)
                {
                    // DB notification to assigner
                    await _taskNotifService.CreateAsync(new TaskNotification
                    {
                        AssignedToUserId = task.AssignedBy.Value,
                        AssignedToName = replierName,
                        CreatedByUserId = currentUserId,
                        CreatedByName = replierName,
                        Title = "Reply on task: " + taskName,
                        Description = replyText ?? "",
                        NotificationType = "TaskReply",
                        Module = "Task",
                        ActionUrl = "/Task/Details/" + taskAssignmentId,
                        Priority = "Medium"
                    });

                    // SignalR real-time push to assigner
                    await _hubContext.Clients.Group("User_" + task.AssignedBy.Value)
                        .SendAsync("ReceiveTaskNotification", new
                        {
                            message = "Reply on " + taskName + ": " + replyText,
                            taskName = taskName,
                            repliedBy = replierName,
                            replyText = replyText,
                            status = status,
                            progress = progress,
                            type = "task_reply",
                            taskId = task.Id,
                            url = "/Task/Details/" + task.Id
                        });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TaskController] Reply notification error: " + ex.Message);
            }

            return Json(new
            {
                success = true,
                reply = new
                {
                    replyText = replyText,
                    replyByName = replierName,
                    statusAtTime = status ?? task.Status,
                    progressAtTime = progress,
                    createdAt = DateTime.Now.ToString("dd-MMM-yyyy hh:mm tt")
                }
            });
        }

        // =============================================
        // GET REPLIES FOR A TASK (using raw SQL)
        // =============================================
        [HttpGet]
        public async Task<IActionResult> GetReplies(int taskId)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return Json(new List<object>());

            List<ReplyDto> replies = new List<ReplyDto>();

            try
            {
                var sql = "SELECT Id, ReplyText, ReplyByName, ReplyByUsername, StatusAtTime, ProgressAtTime, "
                    + "CONVERT(varchar, CreatedAt, 100) AS CreatedAtStr FROM TaskReplies "
                    + "WHERE TaskAssignmentId = " + taskId + " ORDER BY CreatedAt DESC";
                replies = await _context.Database.SqlQueryRaw<ReplyDto>(sql).ToListAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TaskController] GetReplies SQL failed: " + ex.Message);
            }

            return Json(replies);
        }

        // Simple DTO for reading replies (no DbSet needed)
        public class ReplyDto
        {
            public int Id { get; set; }
            public string ReplyText { get; set; } = "";
            public string ReplyByName { get; set; } = "";
            public string ReplyByUsername { get; set; } = "";
            public string StatusAtTime { get; set; } = "";
            public int ProgressAtTime { get; set; }
            public string CreatedAtStr { get; set; } = "";
        }

        // =============================================
        // DELETE TASK (GET - for URL access)
        // =============================================
        [HttpGet]
        public async Task<IActionResult> DeleteTask(int id)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return RedirectToAction("Login", "Account");

            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Delete"))
                return RedirectToAction("AccessDenied", "Account");

            var task = await _context.TaskAssignments.FindAsync(id);
            if (task != null)
            {
                // Delete replies via raw SQL
                try { await _context.Database.ExecuteSqlRawAsync("DELETE FROM TaskReplies WHERE TaskAssignmentId = " + id); }
                catch (Exception ex) { Console.WriteLine("[TaskController] Delete replies failed: " + ex.Message); }

                _context.TaskAssignments.Remove(task);
                await _context.SaveChangesAsync();
            }
            TempData["Success"] = "Task deleted!";
            return RedirectToAction("Index");
        }

        // POST version for AJAX
        [HttpPost]
        public async Task<IActionResult> DeleteTaskPost(int id)
        {
            if (_authService.GetCurrentUserId() <= 0)
                return Json(new { success = false, message = "Not logged in." });

            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            var task = await _context.TaskAssignments.FindAsync(id);
            if (task != null)
            {
                // Delete replies via raw SQL
                try { await _context.Database.ExecuteSqlRawAsync("DELETE FROM TaskReplies WHERE TaskAssignmentId = " + id); }
                catch (Exception ex) { Console.WriteLine("[TaskController] Delete replies failed: " + ex.Message); }

                _context.TaskAssignments.Remove(task);
                await _context.SaveChangesAsync();
            }
            return Json(new { success = true });
        }

        // =============================================
        // TASK STATS
        // =============================================
        public async Task<IActionResult> GetTaskStats()
        {
            var total = await _context.TaskAssignments.CountAsync();
            var pending = await _context.TaskAssignments.CountAsync(t => t.Status == "Pending");
            var inProgress = await _context.TaskAssignments.CountAsync(t => t.Status == "InProgress");
            var completed = await _context.TaskAssignments.CountAsync(t => t.Status == "Completed");
            var overdue = await _context.TaskAssignments.CountAsync(t => t.Status == "Overdue");
            return Json(new { total, pending, inProgress, completed, overdue });
        }
    }
}
