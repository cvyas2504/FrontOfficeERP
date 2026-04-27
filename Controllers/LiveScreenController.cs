using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Services;
using FrontOfficeERP.Data;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class LiveScreenController : Controller
    {
        private readonly LiveScreenService _liveScreen;
        private readonly AuthService _auth;
        private readonly WordDocumentService _wordParser;
        private readonly ApplicationDbContext _context;

        public LiveScreenController(LiveScreenService liveScreen, AuthService auth, WordDocumentService wordParser, ApplicationDbContext context)
        {
            _liveScreen = liveScreen;
            _auth = auth;
            _wordParser = wordParser;
            _context = context;
        }

        private bool IsAdmin()
        {
            if (HttpContext.Session.GetInt32("IsAdmin") == 1) return true;
            if (HttpContext.Session.GetString("Role") == "Admin") return true;
            return false;
        }

        private async Task<bool> CanUserUploadAsync(int userId)
        {
            // 1. Check LiveScreenAccess table
            try
            {
                if (await _liveScreen.CanUserUploadAsync(userId.ToString()))
                    return true;
            }
            catch { }

            // 2. Check UserModuleAccess from session
            var sessionMods = HttpContext.Session.GetString("AccessibleModules") ?? "";
            if (!string.IsNullOrEmpty(sessionMods))
            {
                var modules = sessionMods.Split(',', StringSplitOptions.RemoveEmptyEntries);
                if (modules.Any(m => m.Equals("LiveScreenUpload", StringComparison.OrdinalIgnoreCase)))
                    return true;
            }

            // 3. Check UserModuleAccesses table directly from DB
            try
            {
                var conn = _context.Database.GetDbConnection();
                var wasOpen = conn.State == System.Data.ConnectionState.Open;
                if (!wasOpen) await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM UserModuleAccesses WHERE UserId = @uid AND ModuleName = @mod AND CanView = 1";
                var p1 = cmd.CreateParameter(); p1.ParameterName = "@uid"; p1.Value = userId; cmd.Parameters.Add(p1);
                var p2 = cmd.CreateParameter(); p2.ParameterName = "@mod"; p2.Value = "LiveScreenUpload"; cmd.Parameters.Add(p2);
                var count = (int)await cmd.ExecuteScalarAsync();

                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();

                return count > 0;
            }
            catch { }

            return false;
        }

        // ─── API: Get latest data ──────────────────────────

        [HttpGet]
        public async Task<JsonResult> GetData()
        {
            var data = await _liveScreen.GetLatestDataAsync();
            return Json(new { success = true, data = data });
        }

        // ─── USERS LIST ────────────────────────────────────

        [HttpGet]
        public async Task<JsonResult> GetUsersList()
        {
            var users = await _liveScreen.GetAllUsersAsync();
            var list = users.Select(u => new { id = u.Id, name = u.Name }).ToList();
            return Json(list);
        }

        // ─── UPLOAD PAGE ────────────────────────────────────

        [HttpGet]
        public IActionResult Upload()
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return RedirectToAction("Login", "Auth");

            if (!IsAdmin())
            {
                var hasAccess = CanUserUploadAsync(userId).Result;
                if (!hasAccess)
                    return Content("<script>alert('Access Denied.');window.history.back();</script>", "text/html");
            }

            return View();
        }

        [HttpPost]
        public async Task<JsonResult> UploadFile(IFormFile file)
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return Json(new { success = false, message = "Not logged in." });

            if (!IsAdmin())
            {
                var hasAccess = await CanUserUploadAsync(userId);
                if (!hasAccess)
                    return Json(new { success = false, message = "Access denied." });
            }

            if (file == null || file.Length == 0)
                return Json(new { success = false, message = "No file selected." });

            if (!file.FileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                return Json(new { success = false, message = "Only .docx files are allowed." });

            if (file.Length > 10 * 1024 * 1024)
                return Json(new { success = false, message = "File too large. Max 10MB." });

            try
            {
                using var stream = file.OpenReadStream();
                var result = await _wordParser.ParseAsync(stream, file.FileName);

                if (!result.Success)
                    return Json(new { success = false, message = result.Error });

                var saved = await _liveScreen.SaveDataAsync(
                    result.HtmlContent, result.PlainText, result.FileName, userId.ToString());

                if (saved)
                    return Json(new { success = true, message = "File uploaded and displayed on Live Screen!" });
                else
                    return Json(new { success = false, message = "Failed to save to database." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // ─── ACCESS MANAGEMENT ──────────────────────────────

        [HttpGet]
        public IActionResult ManageAccess()
        {
            var userId = _auth.GetCurrentUserId();
            if (userId <= 0)
                return RedirectToAction("Login", "Auth");

            if (!IsAdmin())
                return Content("<script>alert('Access Denied: Admin only.');window.history.back();</script>", "text/html");

            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetAccessList()
        {
            var list = await _liveScreen.GetAccessListAsync();
            return Json(list);
        }

        [HttpPost]
        public async Task<JsonResult> GrantAccess(string userId, string userName)
        {
            var adminId = _auth.GetCurrentUserId();
            if (adminId <= 0)
                return Json(new { success = false, message = "Not logged in." });

            var granted = await _liveScreen.GrantAccessAsync(userId, userName, adminId.ToString());
            return Json(new { success = granted, message = granted ? "Access granted!" : "Failed to grant access." });
        }

        [HttpPost]
        public async Task<JsonResult> RevokeAccess(int id)
        {
            var revoked = await _liveScreen.RevokeAccessAsync(id);
            return Json(new { success = revoked, message = revoked ? "Access revoked." : "Failed to revoke." });
        }
    }
}
