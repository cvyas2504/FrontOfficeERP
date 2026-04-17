using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Services
{
    public class AuthService
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuthService(ApplicationDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<ApplicationUser?> AuthenticateAsync(string username, string password)
        {
            var user = await _context.Users
                .Include(u => u.Employee)
                .Include(u => u.ModuleAccesses)
                .FirstOrDefaultAsync(u => u.Username == username && u.IsActive);

            if (user == null) return null;

            if (BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                user.LastLogin = DateTime.Now;
                await _context.SaveChangesAsync();
                return user;
            }
            return null;
        }

        public async Task SetSessionAsync(ISession session, ApplicationUser user)
        {
            session.SetInt32("UserId", user.Id);
            session.SetString("Username", user.Username);
            session.SetInt32("IsAdmin", user.IsAdmin ? 1 : 0);
            session.SetString("EmployeeName", user.Employee?.FullName ?? user.Username);
            session.SetInt32("EmployeeId", user.EmployeeId ?? 0);

            // Build accessible module list from UserModuleAccess table
            var accessibleModules = user.ModuleAccesses
                .Where(ma => ma.CanView)
                .Select(ma => ma.ModuleName)
                .Distinct()
                .ToList();

            session.SetString("AccessibleModules", string.Join(",", accessibleModules));
        }

        public ApplicationUser? GetCurrentUser()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null || !session.GetInt32("UserId").HasValue) return null;

            return new ApplicationUser
            {
                Id = session.GetInt32("UserId").Value,
                Username = session.GetString("Username") ?? "",
                EmployeeId = session.GetInt32("EmployeeId"),
                IsAdmin = session.GetInt32("IsAdmin") == 1
            };
        }

        public bool IsAdmin()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            return session?.GetInt32("IsAdmin") == 1;
        }

        public int GetCurrentUserId()
        {
            return _httpContextAccessor.HttpContext?.Session.GetInt32("UserId") ?? 0;
        }

        /// <summary>
        /// Returns the list of accessible module names from the current session.
        /// </summary>
        public List<string> GetAccessibleModules()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            var raw = session?.GetString("AccessibleModules") ?? "";
            if (string.IsNullOrEmpty(raw)) return new List<string>();
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        /// <summary>
        /// Check if current user has access to a specific module from session cache (no DB query).
        /// Admin users always have access.
        /// </summary>
        public bool HasModuleAccess(string moduleName)
        {
            if (IsAdmin()) return true;
            return GetAccessibleModules().Contains(moduleName);
        }

        /// <summary>
        /// Check if current user has specific permission on a module (View/Create/Edit/Delete/Print).
        /// Queries DB for up-to-date data.
        /// Admin users always have full access.
        /// </summary>
        public async Task<bool> HasModuleAccessAsync(string moduleName, string accessType)
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            var userId = session?.GetInt32("UserId");
            if (!userId.HasValue) return false;

            // Admin has full access to everything
            if (session.GetInt32("IsAdmin") == 1) return true;

            var access = await _context.UserModuleAccesses
                .FirstOrDefaultAsync(uma => uma.UserId == userId.Value && uma.ModuleName == moduleName);

            if (access == null) return false;

            return accessType switch
            {
                "View" => access.CanView,
                "Create" => access.CanCreate,
                "Edit" => access.CanEdit,
                "Delete" => access.CanDelete,
                "Print" => access.CanPrint,
                _ => false
            };
        }

        public void ClearSession(ISession session)
        {
            session.Clear();
        }
    }
}
