using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class TaskController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public TaskController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        public async Task<IActionResult> Index(string statusFilter = "all")
        {
            if (!await _authService.HasModuleAccessAsync("Task", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var tasks = _context.TaskAssignments
                .Include(t => t.Employee)
                .Include(t => t.TaskMaster)
                .Include(t => t.AssignedByUser)
                .AsQueryable();

            if (statusFilter != "all")
                tasks = tasks.Where(t => t.Status == statusFilter);

            var taskList = await tasks.OrderByDescending(t => t.CreatedAt).ToListAsync();

            // Update overdue tasks
            var overdue = taskList.Where(t => t.DueDate < DateTime.Today && t.Status != "Completed" && t.Status != "Overdue");
            foreach (var t in overdue)
            {
                t.Status = "Overdue";
            }
            if (overdue.Any()) await _context.SaveChangesAsync();

            ViewBag.TaskMasters = await _context.TaskMasters.Where(tm => tm.IsActive).ToListAsync();
            ViewBag.Employees = await _context.Employees.Where(e => e.IsActive).ToListAsync();
            ViewBag.StatusFilter = statusFilter;

            // Module-level permissions for view buttons
            ViewBag.CanCreate = await _authService.HasModuleAccessAsync("Task", "Create");
            ViewBag.CanEdit = await _authService.HasModuleAccessAsync("Task", "Edit");
            ViewBag.CanDelete = await _authService.HasModuleAccessAsync("Task", "Delete");
            ViewBag.IsAdmin = _authService.IsAdmin();

            return View(taskList);
        }

        [HttpPost]
        public async Task<IActionResult> AssignTask(TaskAssignment assignment)
        {
            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Create"))
                return RedirectToAction("AccessDenied", "Account");

            assignment.AssignedBy = _authService.GetCurrentUserId();
            assignment.AssignedDate = DateTime.Now;
            assignment.Status = "Pending";
            assignment.Progress = 0;
            assignment.CreatedAt = DateTime.Now;
            assignment.UpdatedAt = DateTime.Now;
            _context.TaskAssignments.Add(assignment);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Task assigned successfully!";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProgress(int id, int progress, string status, string remarks)
        {
            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            var task = await _context.TaskAssignments.FindAsync(id);
            if (task == null) return NotFound();

            task.Progress = Math.Min(100, Math.Max(0, progress));
            task.Status = status;
            task.Remarks = remarks;
            task.UpdatedAt = DateTime.Now;

            if (task.Progress == 100) task.Status = "Completed";

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteTask(int id)
        {
            if (!_authService.IsAdmin() && !await _authService.HasModuleAccessAsync("Task", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            var task = await _context.TaskAssignments.FindAsync(id);
            if (task != null) { _context.TaskAssignments.Remove(task); await _context.SaveChangesAsync(); }
            TempData["Success"] = "Task deleted!";
            return RedirectToAction("Index");
        }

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
