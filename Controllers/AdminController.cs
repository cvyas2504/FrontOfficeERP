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

        // Helper: Check if current user is admin or has specific module permission
        private bool CanAccessAdmin(string moduleName)
        {
            return _authService.IsAdmin() || _authService.HasModuleAccess(moduleName);
        }

        // Shared module definitions (used by UserAccess and GetUserModuleAccess)
        private static readonly string[] AllModules = new[]
        {
            "Dashboard", "DutyRoster", "Task", "PdfEditor", "ExcelCompare", "Chat",
            "CashCenter", "CashReport", "CompanyMaster", "MIS", "Report",
            "LiveScreenUpload", "LiveScreenAccess",
            "BroadcastNotification",
            "AdminUsers", "AdminEmployees", "AdminShifts", "AdminTaskMaster"
        };

        private static readonly Dictionary<string, string> ModuleDisplayNames = new()
        {
            { "Dashboard", "Dashboard" }, { "DutyRoster", "Duty Roster" }, { "Task", "To-Do Tasks" },
            { "PdfEditor", "PDF Editor" }, { "ExcelCompare", "Excel Compare" }, { "Chat", "Live Chat" },
            { "CashCenter", "Cash Center" }, { "CashReport", "Cash Counter" }, { "CompanyMaster", "Company Master" },
            { "MIS", "MIS Dashboard" }, { "Report", "Reports" },
            { "LiveScreenUpload", "Live Screen Upload" }, { "LiveScreenAccess", "Live Screen Access" },
            { "BroadcastNotification", "Broadcast Notification" },
            { "AdminUsers", "Admin - Users" }, { "AdminEmployees", "Admin - Employees" },
            { "AdminShifts", "Admin - Duty Shifts" }, { "AdminTaskMaster", "Admin - Task Master" }
        };

        private static readonly Dictionary<string, string> ModuleIcons = new()
        {
            { "Dashboard", "fa-tachometer-alt" }, { "DutyRoster", "fa-calendar-alt" }, { "Task", "fa-clipboard-check" },
            { "PdfEditor", "fa-file-pdf" }, { "ExcelCompare", "fa-file-excel" }, { "Chat", "fa-comments" },
            { "CashCenter", "fa-coins" }, { "CashReport", "fa-cash-register" }, { "CompanyMaster", "fa-building" },
            { "MIS", "fa-chart-pie" }, { "Report", "fa-chart-bar" },
            { "LiveScreenUpload", "fa-upload" }, { "LiveScreenAccess", "fa-key" },
            { "BroadcastNotification", "fa-bullhorn" },
            { "AdminUsers", "fa-users-cog" }, { "AdminEmployees", "fa-id-badge" },
            { "AdminShifts", "fa-clock" }, { "AdminTaskMaster", "fa-tasks" }
        };

        // ==================== USERS ====================
        public async Task<IActionResult> Users()
        {
            if (!CanAccessAdmin("AdminUsers")) return RedirectToAction("AccessDenied", "Account");
            var users = await _context.Users.Include(u => u.Employee).ToListAsync();
            return View(users);
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser(ApplicationUser user, string password)
        {
            try
            {
                if (!CanAccessAdmin("AdminUsers")) return Json(new { success = false, message = "Access denied." });

                if (string.IsNullOrEmpty(password) || password.Length < 6)
                    return Json(new { success = false, message = "Password must be at least 6 characters." });

                var exists = await _context.Users.AnyAsync(u => u.Username == user.Username);
                if (exists)
                    return Json(new { success = false, message = "Username already exists." });

                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
                user.CreatedAt = DateTime.Now;
                user.IsActive = true;
                user.IsAdmin = false;
                user.LastLogin = null;
                _context.Users.Add(user);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "User created successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] CreateUser ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditUser(int id, ApplicationUser user, string? Password)
        {
            try
            {
                if (!CanAccessAdmin("AdminUsers")) return Json(new { success = false, message = "Access denied." });

                var existing = await _context.Users.FindAsync(id);
                if (existing == null) return Json(new { success = false, message = "User not found." });

                var dup = await _context.Users.AnyAsync(u => u.Username == user.Username && u.Id != id);
                if (dup)
                    return Json(new { success = false, message = "Username already exists." });

                existing.Username = user.Username;
                existing.Email = user.Email;
                existing.Phone = user.Phone;
                existing.EmployeeId = user.EmployeeId;
                existing.IsActive = user.IsActive;

                if (!string.IsNullOrEmpty(Password) && Password.Length >= 6)
                    existing.PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password);

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "User updated successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] EditUser ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            if (!CanAccessAdmin("AdminUsers")) return RedirectToAction("AccessDenied", "Account");
            if (id == 1) { TempData["Error"] = "Cannot deactivate default admin user."; return RedirectToAction("Users"); }
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user != null)
                {
                    // Soft delete: mark as inactive instead of removing
                    user.IsActive = false;
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "User deactivated successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot deactivate user: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Users");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> ActivateUser(int id)
        {
            if (!CanAccessAdmin("AdminUsers")) return RedirectToAction("AccessDenied", "Account");
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user != null)
                {
                    user.IsActive = true;
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "User activated successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot activate user: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Users");
        }

        // ==================== EMPLOYEES ====================
        public async Task<IActionResult> Employees()
        {
            if (!CanAccessAdmin("AdminEmployees")) return RedirectToAction("AccessDenied", "Account");
            var employees = await _context.Employees.Include(e => e.DutyShift).ToListAsync();
            return View(employees);
        }

        [HttpPost]
        public async Task<IActionResult> CreateEmployee(Employee employee)
        {
            try
            {
                if (!CanAccessAdmin("AdminEmployees")) return Json(new { success = false, message = "Access denied." });

                employee.CreatedAt = DateTime.Now;
                employee.IsActive = true;
                _context.Employees.Add(employee);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Employee created successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] CreateEmployee ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditEmployee(Employee employee)
        {
            try
            {
                if (!CanAccessAdmin("AdminEmployees")) return Json(new { success = false, message = "Access denied." });

                var existing = await _context.Employees.FindAsync(employee.Id);
                if (existing == null) return Json(new { success = false, message = "Employee not found." });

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
                return Json(new { success = true, message = "Employee updated successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] EditEmployee ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            if (!CanAccessAdmin("AdminEmployees")) return RedirectToAction("AccessDenied", "Account");
            try
            {
                var emp = await _context.Employees.FindAsync(id);
                if (emp != null)
                {
                    // Soft delete: mark as inactive instead of removing
                    emp.IsActive = false;
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "Employee deactivated successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot deactivate: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Employees");
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> ActivateEmployee(int id)
        {
            if (!CanAccessAdmin("AdminEmployees")) return RedirectToAction("AccessDenied", "Account");
            try
            {
                var emp = await _context.Employees.FindAsync(id);
                if (emp != null)
                {
                    emp.IsActive = true;
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "Employee activated successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot activate: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Employees");
        }

        // ==================== DUTY SHIFTS ====================
        public async Task<IActionResult> Shifts()
        {
            if (!CanAccessAdmin("AdminShifts")) return RedirectToAction("AccessDenied", "Account");
            var shifts = await _context.DutyShifts.ToListAsync();
            return View(shifts);
        }

        [HttpPost]
        public async Task<IActionResult> CreateShift(DutyShift shift)
        {
            try
            {
                if (!CanAccessAdmin("AdminShifts")) return Json(new { success = false, message = "Access denied." });

                shift.CreatedAt = DateTime.Now;
                shift.IsActive = true;
                _context.DutyShifts.Add(shift);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Shift created successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] CreateShift ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditShift(DutyShift shift)
        {
            try
            {
                if (!CanAccessAdmin("AdminShifts")) return Json(new { success = false, message = "Access denied." });

                var existing = await _context.DutyShifts.FindAsync(shift.Id);
                if (existing == null) return Json(new { success = false, message = "Shift not found." });

                existing.ShiftName = shift.ShiftName;
                existing.StartTime = shift.StartTime;
                existing.EndTime = shift.EndTime;
                existing.DisplayText = shift.DisplayText;
                existing.ShiftType = shift.ShiftType;
                existing.IsActive = shift.IsActive;

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Shift updated successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] EditShift ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteShift(int id)
        {
            if (!CanAccessAdmin("AdminShifts")) return RedirectToAction("AccessDenied", "Account");
            try
            {
                var shift = await _context.DutyShifts.FindAsync(id);
                if (shift != null) { _context.DutyShifts.Remove(shift); await _context.SaveChangesAsync(); }
                TempData["Success"] = "Shift deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot delete: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("Shifts");
        }

        // ==================== TASK MASTERS ====================
        public async Task<IActionResult> TaskMasters()
        {
            if (!CanAccessAdmin("AdminTaskMaster")) return RedirectToAction("AccessDenied", "Account");
            var tasks = await _context.TaskMasters.ToListAsync();
            return View(tasks);
        }

        [HttpPost]
        public async Task<IActionResult> CreateTaskMaster(TaskMaster task)
        {
            try
            {
                if (!CanAccessAdmin("AdminTaskMaster")) return Json(new { success = false, message = "Access denied." });

                task.CreatedAt = DateTime.Now;
                task.IsActive = true;
                _context.TaskMasters.Add(task);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Task created successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] CreateTaskMaster ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditTaskMaster(TaskMaster task)
        {
            try
            {
                if (!CanAccessAdmin("AdminTaskMaster")) return Json(new { success = false, message = "Access denied." });

                var existing = await _context.TaskMasters.FindAsync(task.Id);
                if (existing == null) return Json(new { success = false, message = "Task not found." });

                existing.TaskName = task.TaskName;
                existing.Description = task.Description;
                existing.Category = task.Category;
                existing.Priority = task.Priority;
                existing.IsActive = task.IsActive;

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Task updated successfully!" });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Admin] EditTaskMaster ERROR: {ex.GetBaseException().Message}");
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [AcceptVerbs("Get", "Post")]
        public async Task<IActionResult> DeleteTaskMaster(int id)
        {
            if (!CanAccessAdmin("AdminTaskMaster")) return RedirectToAction("AccessDenied", "Account");
            try
            {
                var task = await _context.TaskMasters.FindAsync(id);
                if (task != null) { _context.TaskMasters.Remove(task); await _context.SaveChangesAsync(); }
                TempData["Success"] = "Task deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Cannot delete: " + ex.GetBaseException().Message;
            }
            return RedirectToAction("TaskMasters");
        }

        // ==================== USER ACCESS ====================
        public async Task<IActionResult> UserAccess(int? userId)
        {
            if (!_authService.IsAdmin()) return RedirectToAction("AccessDenied", "Account");

            var allUsers = await _context.Users
                .Where(u => u.IsActive)
                .OrderBy(u => u.Username)
                .Select(u => new { u.Id, u.Username, u.IsAdmin })
                .ToListAsync();

            ViewBag.AllUsers = allUsers;
            ViewBag.SelectedUserId = userId;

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

            var userAccesses = user.ModuleAccesses.ToList();

            var viewModel = AllModules.Select(mod =>
            {
                var ua = userAccesses.FirstOrDefault(a => a.ModuleName == mod);
                return new
                {
                    ModuleName = mod,
                    DisplayName = ModuleDisplayNames.GetValueOrDefault(mod, mod),
                    Icon = ModuleIcons.GetValueOrDefault(mod, "fa-cube"),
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

        [HttpGet]
        public async Task<IActionResult> GetUserModuleAccess(int userId)
        {
            if (!_authService.IsAdmin()) return Json(new { success = false, message = "Access denied." });

            var user = await _context.Users
                .Include(u => u.ModuleAccesses)
                .FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Json(new { success = false, message = "User not found." });

            var modules = AllModules.Select(mod =>
            {
                var ua = user.ModuleAccesses.FirstOrDefault(a => a.ModuleName == mod);
                return new
                {
                    moduleName = mod,
                    displayName = ModuleDisplayNames.GetValueOrDefault(mod, mod),
                    icon = ModuleIcons.GetValueOrDefault(mod, "fa-cube"),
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

        // ==================== SAVE ALL USER ACCESS ====================
        [HttpPost]
        public async Task<IActionResult> SaveAllUserModuleAccess([FromBody] SaveAllAccessRequest? request)
        {
            try
            {
                if (!_authService.IsAdmin()) return Json(new { success = false, message = "Access denied." });
                if (request == null || request.UserId <= 0 || request.Modules == null)
                    return Json(new { success = false, message = "Invalid request." });

                var existing = await _context.UserModuleAccesses
                    .Where(uma => uma.UserId == request.UserId)
                    .ToListAsync();

                if (existing.Any())
                {
                    _context.UserModuleAccesses.RemoveRange(existing);
                    await _context.SaveChangesAsync();
                }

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

        // ==================== TOGGLE ADMIN ====================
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
