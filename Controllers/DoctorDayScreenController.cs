using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Data;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace FrontOfficeERP.Controllers
{
    public class DoctorDayScreenController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly WordDocumentService _wordService;
        private readonly LiveScreenService _liveScreen;

        public DoctorDayScreenController(ApplicationDbContext context, WordDocumentService wordService, LiveScreenService liveScreen)
        {
            _context = context;
            _wordService = wordService;
            _liveScreen = liveScreen;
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

        // =====================================================
        // GET: Get the current live screen content
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> GetContent()
        {
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                await EnsureTableExistsAsync(conn);

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT TOP 1 Id, Title, HtmlContent, UploadedBy, UploadedAt, FileName
                    FROM DoctorDayScreens 
                    WHERE IsActive = 1 
                    ORDER BY UploadedAt DESC";

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return Json(new
                    {
                        success = true,
                        id = reader.GetInt32(0),
                        title = reader.IsDBNull(1) ? "Doctor Day Unit" : reader.GetString(1),
                        htmlContent = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        uploadedBy = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                        uploadedAt = reader.GetDateTime(4),
                        fileName = reader.IsDBNull(5) ? "" : reader.GetString(5)
                    });
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[DoctorDayScreen] GetContent error: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }

            return Json(new { success = false, htmlContent = "", title = "No Content" });
        }

        // =====================================================
        // POST: Upload a Word file (.docx)
        // =====================================================
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Upload(IFormFile file, string? title)
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;

            if (userId <= 0)
                return Json(new { success = false, error = "Not logged in." });

            // Admin OR granted user can upload
            bool canUpload = false;
            if (IsAdmin())
            {
                canUpload = true;
            }
            else
            {
                canUpload = await CanUserUploadAsync(userId);
            }

            if (!canUpload)
                return Json(new { success = false, error = "Access denied. You do not have upload permission." });

            if (file == null || file.Length == 0)
                return Json(new { success = false, error = "No file selected." });

            var ext = Path.GetExtension(file.FileName).ToLower();
            if (ext != ".docx")
                return Json(new { success = false, error = "Only .docx files are supported." });

            try
            {
                using var stream = file.OpenReadStream();
                var result = await _wordService.ParseAsync(stream, file.FileName);

                if (!result.Success)
                    return Json(new { success = false, error = result.Error });

                // Save file to disk
                var uploadsDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "doctorday");
                Directory.CreateDirectory(uploadsDir);
                var savedFileName = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + file.FileName;
                var savedPath = Path.Combine(uploadsDir, savedFileName);

                using (var fileStream = new FileStream(savedPath, FileMode.Create))
                {
                    await file.CopyToAsync(fileStream);
                }

                // Save to database
                var conn = _context.Database.GetDbConnection();
                var wasOpen = conn.State == System.Data.ConnectionState.Open;
                try
                {
                    if (!wasOpen) await conn.OpenAsync();
                    await EnsureTableExistsAsync(conn);

                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO DoctorDayScreens (Title, HtmlContent, PlainText, FileName, FilePath, UploadedBy, IsActive, UploadedAt)
                        VALUES (@title, @html, @plain, @fileName, @filePath, @userId, 1, GETDATE())";
                    AddParam(cmd, "@title", title ?? "Doctor Day Unit");
                    AddParam(cmd, "@html", result.HtmlContent);
                    AddParam(cmd, "@plain", result.PlainText);
                    AddParam(cmd, "@fileName", savedFileName);
                    AddParam(cmd, "@filePath", "/uploads/doctorday/" + savedFileName);
                    AddParam(cmd, "@userId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }
                finally
                {
                    if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                        await conn.CloseAsync();
                }

                return Json(new
                {
                    success = true,
                    htmlContent = result.HtmlContent,
                    title = title ?? "Doctor Day Unit",
                    fileName = file.FileName,
                    rowCount = result.RowCount
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        // =====================================================
        // POST: Clear the live screen
        // =====================================================
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Clear()
        {
            if (!IsAdmin())
                return Json(new { success = false, error = "Only admin can clear." });

            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                await EnsureTableExistsAsync(conn);

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE DoctorDayScreens SET IsActive = 0 WHERE IsActive = 1";
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }

            return Json(new { success = true });
        }

        // =====================================================
        // POST: Update title only
        // =====================================================
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdateTitle([FromBody] UpdateTitleRequest req)
        {
            if (!IsAdmin())
                return Json(new { success = false, error = "Only admin can update." });

            if (string.IsNullOrWhiteSpace(req.Title))
                return Json(new { success = false, error = "Title is required." });

            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                await EnsureTableExistsAsync(conn);

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE DoctorDayScreens SET Title = @title 
                    WHERE IsActive = 1 AND Id = (SELECT TOP 1 Id FROM DoctorDayScreens WHERE IsActive = 1 ORDER BY UploadedAt DESC)";
                AddParam(cmd, "@title", req.Title);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }

            return Json(new { success = true });
        }

        // =====================================================
        // Helper: Auto-create table if not exists
        // =====================================================
        private async Task EnsureTableExistsAsync(DbConnection conn)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='DoctorDayScreens')
                BEGIN
                    CREATE TABLE [dbo].[DoctorDayScreens](
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Title NVARCHAR(200) NOT NULL DEFAULT 'Doctor Day Unit',
                        HtmlContent NVARCHAR(MAX) NULL,
                        PlainText NVARCHAR(MAX) NULL,
                        FileName NVARCHAR(500) NULL,
                        FilePath NVARCHAR(500) NULL,
                        UploadedBy INT NULL,
                        IsActive BIT NOT NULL DEFAULT 1,
                        UploadedAt DATETIME NOT NULL DEFAULT GETDATE()
                    );
                    CREATE NONCLUSTERED INDEX IX_DoctorDayScreens_Active ON DoctorDayScreens(IsActive, UploadedAt DESC);
                END";
            await cmd.ExecuteNonQueryAsync();
        }

        private static void AddParam(DbCommand cmd, string name, object value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
    }

    public class UpdateTitleRequest
    {
        public string Title { get; set; } = "";
    }
}
