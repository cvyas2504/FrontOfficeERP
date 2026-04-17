using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public AdminController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        // ==================== USERS ====================
        public async Task<IActionResult> Users()
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var users = await _context.Users.Include(u => u.Employee).ToListAsync();
            return View(users);
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser(ApplicationUser user, string password)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");

            if (string.IsNullOrEmpty(password) || password.Length < 6)
            {
                TempData["Error"] = "Password must be at least 6 characters.";
                return RedirectToAction("Users");
            }

            // Check duplicate username
            var exists = await _context.Users.AnyAsync(u => u.Username == user.Username);
            if (exists)
            {
                TempData["Error"] = "Username already exists.";
                return RedirectToAction("Users");
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            user.CreatedAt = DateTime.Now;
            user.IsActive = true;
            user.IsAdmin = false;
            user.LastLogin = null;
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            TempData["Success"] = "User created successfully!";
            return RedirectToAction("Users");
        }

        [HttpPost]
        public async Task<IActionResult> EditUser(int id, ApplicationUser user, string? newPassword)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");

            var existing = await _context.Users.FindAsync(id);
            if (existing == null) return NotFound();

            // Check duplicate username (exclude current user)
            var dup = await _context.Users.AnyAsync(u => u.Username == user.Username && u.Id != id);
            if (dup)
            {
                TempData["Error"] = "Username already exists.";
                return RedirectToAction("Users");
            }

            existing.Username = user.Username;
            existing.Email = user.Email;
            existing.Phone = user.Phone;
            existing.EmployeeId = user.EmployeeId;
            existing.IsActive = user.IsActive;
            // Never change IsAdmin from user edit form — only DB admin can set it

            if (!string.IsNullOrEmpty(newPassword))
                existing.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            await _context.SaveChangesAsync();
            TempData["Success"] = "User updated successfully!";
            return RedirectToAction("Users");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            if (id == 1) { TempData["Error"] = "Cannot delete default admin user."; return RedirectToAction("Users"); }
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user != null)
                {
                    // Remove dependent records first to avoid FK constraint errors
                    var chatMsgs = await _context.ChatMessages.Where(cm => cm.SenderId == id || cm.ReceiverId == id).ToListAsync();
                    _context.ChatMessages.RemoveRange(chatMsgs);

                    var access = await _context.UserModuleAccesses.Where(uma => uma.UserId == id).ToListAsync();
                    _context.UserModuleAccesses.RemoveRange(access);

                    _context.Users.Remove(user);
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "User deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot delete user: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Users");
        }

        // ==================== EMPLOYEES ====================
        public async Task<IActionResult> Employees()
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var employees = await _context.Employees.Include(e => e.DutyShift).ToListAsync();
            return View(employees);
        }

        [HttpPost]
        public async Task<IActionResult> CreateEmployee(Employee employee)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            employee.CreatedAt = DateTime.Now;
            employee.IsActive = true;
            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Employee created successfully!";
            return RedirectToAction("Employees");
        }

        [HttpPost]
        public async Task<IActionResult> EditEmployee(Employee employee)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var existing = await _context.Employees.FindAsync(employee.Id);
            if (existing == null) return NotFound();

            existing.FullName = employee.FullName;
            existing.EmployeeCode = employee.EmployeeCode;
            existing.Designation = employee.Designation;
            existing.Department = employee.Department;
            existing.Phone = employee.Phone;
            existing.Email = employee.Email;
            existing.DateOfJoining = employee.DateOfJoining;
            existing.DutyShiftId = employee.DutyShiftId;
            existing.IsActive = employee.IsActive;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Employee updated successfully!";
            return RedirectToAction("Employees");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var emp = await _context.Employees.FindAsync(id);
            if (emp != null) { _context.Employees.Remove(emp); await _context.SaveChangesAsync(); }
            TempData["Success"] = "Employee deleted successfully!";
            return RedirectToAction("Employees");
        }

        // ==================== DUTY SHIFTS ====================
        public async Task<IActionResult> Shifts()
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var shifts = await _context.DutyShifts.ToListAsync();
            return View(shifts);
        }

        [HttpPost]
        public async Task<IActionResult> CreateShift(DutyShift shift)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            shift.CreatedAt = DateTime.Now;
            shift.IsActive = true;
            _context.DutyShifts.Add(shift);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Shift created successfully!";
            return RedirectToAction("Shifts");
        }

        [HttpPost]
        public async Task<IActionResult> EditShift(DutyShift shift)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var existing = await _context.DutyShifts.FindAsync(shift.Id);
            if (existing == null) return NotFound();

            existing.ShiftName = shift.ShiftName;
            existing.StartTime = shift.StartTime;
            existing.EndTime = shift.EndTime;
            existing.DisplayText = shift.DisplayText;
            existing.ShiftType = shift.ShiftType;
            existing.IsActive = shift.IsActive;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Shift updated successfully!";
            return RedirectToAction("Shifts");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteShift(int id)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var shift = await _context.DutyShifts.FindAsync(id);
            if (shift != null) { _context.DutyShifts.Remove(shift); await _context.SaveChangesAsync(); }
            TempData["Success"] = "Shift deleted successfully!";
            return RedirectToAction("Shifts");
        }

        // ==================== TASK MASTERS ====================
        public async Task<IActionResult> TaskMasters()
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var tasks = await _context.TaskMasters.ToListAsync();
            return View(tasks);
        }

        [HttpPost]
        public async Task<IActionResult> CreateTaskMaster(TaskMaster task)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            task.CreatedAt = DateTime.Now;
            task.IsActive = true;
            _context.TaskMasters.Add(task);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Task created successfully!";
            return RedirectToAction("TaskMasters");
        }

        [HttpPost]
        public async Task<IActionResult> EditTaskMaster(TaskMaster task)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var existing = await _context.TaskMasters.FindAsync(task.Id);
            if (existing == null) return NotFound();

            existing.TaskName = task.TaskName;
            existing.Description = task.Description;
            existing.Category = task.Category;
            existing.Priority = task.Priority;
            existing.IsActive = task.IsActive;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Task updated successfully!";
            return RedirectToAction("TaskMasters");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteTaskMaster(int id)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");
            var task = await _context.TaskMasters.FindAsync(id);
            if (task != null) { _context.TaskMasters.Remove(task); await _context.SaveChangesAsync(); }
            TempData["Success"] = "Task deleted successfully!";
            return RedirectToAction("TaskMasters");
        }

        // ==================== USER ACCESS ====================
        public async Task<IActionResult> UserAccess(int? userId)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");

            // Get all active users for the dropdown
            var allUsers = await _context.Users
                .Where(u => u.IsActive)
                .OrderBy(u => u.Username)
                .Select(u => new { u.Id, u.Username, u.IsAdmin })
                .ToListAsync();

            ViewBag.AllUsers = allUsers;
            ViewBag.SelectedUserId = userId;

            // If no userId, return empty view (user will select from dropdown)
            if (!userId.HasValue)
                return View(new List<dynamic>());

            var user = await _context.Users
                .Include(u => u.ModuleAccesses)
                .FirstOrDefaultAsync(u => u.Id == userId.Value);
            if (user == null)
            {
                TempData["Error"] = "User not found.";
                return View(new List<dynamic>());
            }

            var allModules = new[] { "Dashboard", "DutyRoster", "Task", "PdfEditor", "ExcelCompare", "Chat", "CashCenter", "CashReport", "CompanyMaster", "MIS" };
            var userAccesses = user.ModuleAccesses.ToList();

            var moduleDisplayNames = new Dictionary<string, string>
            {
                { "Dashboard", "Dashboard" }, { "DutyRoster", "Duty Roster" }, { "Task", "To-Do Tasks" },
                { "PdfEditor", "PDF Editor" }, { "ExcelCompare", "Excel Compare" }, { "Chat", "Live Chat" },
                { "CashCenter", "Cash Center" }, { "CashReport", "Cash Counter" }, { "CompanyMaster", "Company Master" },
                { "MIS", "MIS Dashboard" }
            };
            var moduleIcons = new Dictionary<string, string>
            {
                { "Dashboard", "fa-tachometer-alt" }, { "DutyRoster", "fa-calendar-alt" }, { "Task", "fa-clipboard-check" },
                { "PdfEditor", "fa-file-pdf" }, { "ExcelCompare", "fa-file-excel" }, { "Chat", "fa-comments" },
                { "CashCenter", "fa-coins" }, { "CashReport", "fa-cash-register" }, { "CompanyMaster", "fa-building" },
                { "MIS", "fa-chart-pie" }
            };

            var viewModel = allModules.Select(mod =>
            {
                var ua = userAccesses.FirstOrDefault(a => a.ModuleName == mod);
                return new
                {
                    ModuleName = mod,
                    DisplayName = moduleDisplayNames.GetValueOrDefault(mod, mod),
                    Icon = moduleIcons.GetValueOrDefault(mod, "fa-cube"),
                    HasAccess = ua != null,
                    CanView = ua?.CanView ?? false,
                    CanCreate = ua?.CanCreate ?? false,
                    CanEdit = ua?.CanEdit ?? false,
                    CanDelete = ua?.CanDelete ?? false,
                    CanPrint = ua?.CanPrint ?? false
                };
            }).ToList();

            ViewBag.UserName = user.Username;
            ViewBag.UserId = user.Id;
            ViewBag.IsAdmin = user.IsAdmin;
            return View(viewModel);
        }

        // API: Get module access for a user (JSON for AJAX)
        [HttpGet]
        public async Task<IActionResult> GetUserModuleAccess(int userId)
        {
            if (!_authService.IsAdmin()) return Json(new { success = false, message = "Access denied." });

            var user = await _context.Users
                .Include(u => u.ModuleAccesses)
                .FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Json(new { success = false, message = "User not found." });

            var allModules = new[] { "Dashboard", "DutyRoster", "Task", "PdfEditor", "ExcelCompare", "Chat", "CashCenter", "CashReport", "CompanyMaster", "MIS" };
            var moduleDisplayNames = new Dictionary<string, string>
            {
                { "Dashboard", "Dashboard" }, { "DutyRoster", "Duty Roster" }, { "Task", "To-Do Tasks" },
                { "PdfEditor", "PDF Editor" }, { "ExcelCompare", "Excel Compare" }, { "Chat", "Live Chat" },
                { "CashCenter", "Cash Center" }, { "CashReport", "Cash Counter" }, { "CompanyMaster", "Company Master" },
                { "MIS", "MIS Dashboard" }
            };
            var moduleIcons = new Dictionary<string, string>
            {
                { "Dashboard", "fa-tachometer-alt" }, { "DutyRoster", "fa-calendar-alt" }, { "Task", "fa-clipboard-check" },
                { "PdfEditor", "fa-file-pdf" }, { "ExcelCompare", "fa-file-excel" }, { "Chat", "fa-comments" },
                { "CashCenter", "fa-coins" }, { "CashReport", "fa-cash-register" }, { "CompanyMaster", "fa-building" },
                { "MIS", "fa-chart-pie" }
            };

            var modules = allModules.Select(mod =>
            {
                var ua = user.ModuleAccesses.FirstOrDefault(a => a.ModuleName == mod);
                return new
                {
                    moduleName = mod,
                    displayName = moduleDisplayNames.GetValueOrDefault(mod, mod),
                    icon = moduleIcons.GetValueOrDefault(mod, "fa-cube"),
                    hasAccess = ua != null,
                    canView = ua?.CanView ?? false,
                    canCreate = ua?.CanCreate ?? false,
                    canEdit = ua?.CanEdit ?? false,
                    canDelete = ua?.CanDelete ?? false,
                    canPrint = ua?.CanPrint ?? false
                };
            }).ToList();

            return Json(new
            {
                success = true,
                userName = user.Username,
                userId = user.Id,
                isAdmin = user.IsAdmin,
                modules = modules
            });
        }

        // ==================== SAVE ALL USER ACCESS (batch) ====================
        [HttpPost]
        public async Task<IActionResult> SaveAllUserModuleAccess([FromBody] SaveAllAccessRequest? request)
        {
            try
            {
                if (!_authService.IsAdmin()) return Json(new { success = false, message = "Access denied." });
                if (request == null || request.UserId <= 0 || request.Modules == null)
                    return Json(new { success = false, message = "Invalid request." });

                // Remove all existing user-level overrides for this user
                var existing = await _context.UserModuleAccesses
                    .Where(uma => uma.UserId == request.UserId)
                    .ToListAsync();

                if (existing.Any())
                {
                    _context.UserModuleAccesses.RemoveRange(existing);
                    await _context.SaveChangesAsync(); // Save removal first to avoid unique constraint
                }

                // Add new overrides
                foreach (var mod in request.Modules)
                {
                    _context.UserModuleAccesses.Add(new UserModuleAccess
                    {
                        UserId = request.UserId,
                        ModuleName = mod.ModuleName,
                        CanView = mod.CanView,
                        CanCreate = mod.CanCreate,
                        CanEdit = mod.CanEdit,
                        CanDelete = mod.CanDelete,
                        CanPrint = mod.CanPrint,
                        CreatedAt = DateTime.Now
                    });
                }

                await _context.SaveChangesAsync();

                // Refresh session if user is editing themselves
                var sessionUserId = _authService.GetCurrentUserId();
                if (sessionUserId > 0 && request.UserId == sessionUserId)
                {
                    var newAccess = await _context.UserModuleAccesses
                        .Where(uma => uma.UserId == request.UserId && uma.CanView)
                        .Select(uma => uma.ModuleName)
                        .ToListAsync();
                    HttpContext.Session.SetString("AccessibleModules", string.Join(",", newAccess));
                }

                return Json(new { success = true, message = "Module access saved successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] SaveAllUserModuleAccess ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error saving access: " + ex.GetBaseException().Message });
            }
        }

        // ==================== TOGGLE ADMIN STATUS ====================
        [HttpPost]
        public async Task<IActionResult> ToggleAdmin(int userId)
        {
            if (!_authService.IsAdmin()) return Json(new { success = false, message = "Access denied." });
            if (userId == 1) return Json(new { success = false, message = "Cannot change default admin status." });

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return Json(new { success = false, message = "User not found." });

            user.IsAdmin = !user.IsAdmin;
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = user.IsAdmin ? "Admin access granted." : "Admin access revoked.", isAdmin = user.IsAdmin });
        }

        // Helper: Get data for dropdowns
        public IActionResult GetEmployees() => Json(_context.Employees.Where(e => e.IsActive).ToList());
        public IActionResult GetShifts() => Json(_context.DutyShifts.Where(s => s.IsActive).ToList());
    }
}
