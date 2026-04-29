using FrontOfficeERP.Models;
using System.Data;
using Microsoft.Data.SqlClient;

namespace FrontOfficeERP.Services
{
    public class LiveScreenService
    {
        private readonly string _connStr;

        public LiveScreenService(IConfiguration config)
        {
            _connStr = config.GetConnectionString("DefaultConnection")
                       ?? throw new Exception("Connection string not found.");
        }

        // ─── DATA ───────────────────────────────────────────

        public async Task<LiveScreenData?> GetLatestDataAsync()
        {
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    "SELECT TOP 1 Id, UploadedBy, FileName, HtmlContent, PlainText, UploadedAt, IsActive " +
                    "FROM LiveScreenData WHERE IsActive = 1 ORDER BY UploadedAt DESC", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return new LiveScreenData
                    {
                        Id = (int)reader["Id"],
                        UploadedBy = reader["UploadedBy"]?.ToString() ?? "",
                        FileName = reader["FileName"]?.ToString() ?? "",
                        HtmlContent = reader["HtmlContent"]?.ToString() ?? "",
                        PlainText = reader["PlainText"]?.ToString() ?? "",
                        UploadedAt = reader["UploadedAt"] is DateTime dt ? dt : DateTime.Now,
                        IsActive = true
                    };
                }
            }
            catch { }
            return null;
        }

        public async Task<bool> SaveDataAsync(string htmlContent, string plainText, string fileName, string uploadedBy)
        {
            try
            {
                // Deactivate all old entries first
                using (var conn = new SqlConnection(_connStr))
                {
                    await conn.OpenAsync();
                    using var cmd = new SqlCommand("UPDATE LiveScreenData SET IsActive = 0", conn);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Insert new entry
                using var conn2 = new SqlConnection(_connStr);
                await conn2.OpenAsync();
                using var cmd2 = new SqlCommand(
                    "INSERT INTO LiveScreenData (UploadedBy, FileName, HtmlContent, PlainText, IsActive) " +
                    "VALUES (@UploadedBy, @FileName, @HtmlContent, @PlainText, 1)", conn2);
                cmd2.Parameters.AddWithValue("@UploadedBy", uploadedBy);
                cmd2.Parameters.AddWithValue("@FileName", fileName);
                cmd2.Parameters.AddWithValue("@HtmlContent", htmlContent);
                cmd2.Parameters.AddWithValue("@PlainText", plainText);
                await cmd2.ExecuteNonQueryAsync();
                return true;
            }
            catch { return false; }
        }

        // ─── ACCESS CONTROL ─────────────────────────────────

        public async Task<bool> CanUserUploadAsync(string userId)
        {
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM LiveScreenAccess WHERE UserId = @UserId AND CanUpload = 1", conn);
                cmd.Parameters.AddWithValue("@UserId", userId);
                var count = (int)await cmd.ExecuteScalarAsync();
                return count > 0;
            }
            catch { return false; }
        }

        public async Task<List<LiveScreenAccess>> GetAccessListAsync()
        {
            var list = new List<LiveScreenAccess>();
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    "SELECT Id, UserId, UserName, CanUpload, GrantedBy, GrantedAt " +
                    "FROM LiveScreenAccess ORDER BY GrantedAt DESC", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new LiveScreenAccess
                    {
                        Id = (int)reader["Id"],
                        UserId = reader["UserId"]?.ToString() ?? "",
                        UserName = reader["UserName"]?.ToString() ?? "",
                        CanUpload = (bool)reader["CanUpload"],
                        GrantedBy = reader["GrantedBy"]?.ToString() ?? "",
                        GrantedAt = reader["GrantedAt"] is DateTime dt ? dt : DateTime.Now
                    });
                }
            }
            catch { }
            return list;
        }

        public async Task<bool> GrantAccessAsync(string userId, string userName, string grantedBy)
        {
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();

                // ── 1. Upsert LiveScreenAccess table ──
                using var checkCmd = new SqlCommand(
                    "SELECT COUNT(*) FROM LiveScreenAccess WHERE UserId = @UserId", conn);
                checkCmd.Parameters.AddWithValue("@UserId", userId);
                var exists = (int)await checkCmd.ExecuteScalarAsync() > 0;

                if (exists)
                {
                    using var updateCmd = new SqlCommand(
                        "UPDATE LiveScreenAccess SET CanUpload = 1, GrantedBy = @GrantedBy, GrantedAt = GETDATE() WHERE UserId = @UserId", conn);
                    updateCmd.Parameters.AddWithValue("@UserId", userId);
                    updateCmd.Parameters.AddWithValue("@GrantedBy", grantedBy);
                    await updateCmd.ExecuteNonQueryAsync();
                }
                else
                {
                    using var insertCmd = new SqlCommand(
                        "INSERT INTO LiveScreenAccess (UserId, UserName, CanUpload, GrantedBy) VALUES (@UserId, @UserName, 1, @GrantedBy)", conn);
                    insertCmd.Parameters.AddWithValue("@UserId", userId);
                    insertCmd.Parameters.AddWithValue("@UserName", userName);
                    insertCmd.Parameters.AddWithValue("@GrantedBy", grantedBy);
                    await insertCmd.ExecuteNonQueryAsync();
                }

                // ── 2. Sync UserModuleAccesses — LiveScreenUpload ──
                await SyncModuleAccess(conn, userId, "LiveScreenUpload", true);
                // ── 3. Sync UserModuleAccesses — LiveScreenAccess ──
                await SyncModuleAccess(conn, userId, "LiveScreenAccess", true);

                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] GrantAccessAsync error: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RevokeAccessAsync(int id, string? userId = null)
        {
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();

                // If userId not provided, look it up from LiveScreenAccess
                if (string.IsNullOrEmpty(userId))
                {
                    using var lookupCmd = new SqlCommand(
                        "SELECT UserId FROM LiveScreenAccess WHERE Id = @Id", conn);
                    lookupCmd.Parameters.AddWithValue("@Id", id);
                    var result = await lookupCmd.ExecuteScalarAsync();
                    if (result == null) return false;
                    userId = result.ToString();
                }

                // ── 1. Delete from LiveScreenAccess ──
                using var deleteCmd = new SqlCommand("DELETE FROM LiveScreenAccess WHERE Id = @Id", conn);
                deleteCmd.Parameters.AddWithValue("@Id", id);
                await deleteCmd.ExecuteNonQueryAsync();

                // ── 2. Remove from UserModuleAccesses ──
                await SyncModuleAccess(conn, userId!, "LiveScreenUpload", false);
                await SyncModuleAccess(conn, userId!, "LiveScreenAccess", false);

                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] RevokeAccessAsync error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Helper: Insert or delete a module access row in UserModuleAccesses.
        /// When grant=false, removes the row so the session picks it up on next login.
        /// </summary>
        private async Task SyncModuleAccess(SqlConnection conn, string userId, string moduleName, bool grant)
        {
            try
            {
                if (grant)
                {
                    // Upsert: delete first then insert (avoids duplicate key)
                    using var delCmd = new SqlCommand(
                        "DELETE FROM UserModuleAccesses WHERE UserId = @UserId AND ModuleName = @ModuleName", conn);
                    delCmd.Parameters.AddWithValue("@UserId", int.Parse(userId));
                    delCmd.Parameters.AddWithValue("@ModuleName", moduleName);
                    await delCmd.ExecuteNonQueryAsync();

                    using var insCmd = new SqlCommand(
                        "INSERT INTO UserModuleAccesses (UserId, ModuleName, CanView, CanCreate, CanEdit, CanDelete, CanPrint, CreatedAt) " +
                        "VALUES (@UserId, @ModuleName, 1, 0, 0, 0, 0, GETDATE())", conn);
                    insCmd.Parameters.AddWithValue("@UserId", int.Parse(userId));
                    insCmd.Parameters.AddWithValue("@ModuleName", moduleName);
                    await insCmd.ExecuteNonQueryAsync();
                }
                else
                {
                    using var delCmd = new SqlCommand(
                        "DELETE FROM UserModuleAccesses WHERE UserId = @UserId AND ModuleName = @ModuleName", conn);
                    delCmd.Parameters.AddWithValue("@UserId", int.Parse(userId));
                    delCmd.Parameters.AddWithValue("@ModuleName", moduleName);
                    await delCmd.ExecuteNonQueryAsync();
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] SyncModuleAccess({moduleName}) error: {ex.Message}");
            }
        }

        // ─── USERS LIST (for admin to pick) ────────────────

        public async Task<List<(string Id, string Name)>> GetAllUsersAsync()
        {
            var list = new List<(string, string)>();

            // ── Level 1: Full query with IsActive filter + Employee full name ──
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(@"
                    SELECT u.Id, ISNULL(e.FullName, u.Username) AS DisplayName
                    FROM Users u
                    LEFT JOIN Employees e ON u.EmployeeId = e.Id
                    WHERE u.IsActive = 1
                    ORDER BY DisplayName", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var id = reader["Id"]?.ToString() ?? "";
                    var name = reader["DisplayName"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(id))
                        list.Add((id, name));
                }
                if (list.Count > 0) return list;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] GetAllUsers L1 error: {ex.Message}");
            }

            // ── Level 2: Without IsActive filter (fallback) ──
            try
            {
                list.Clear();
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(@"
                    SELECT u.Id, ISNULL(e.FullName, u.Username) AS DisplayName
                    FROM Users u
                    LEFT JOIN Employees e ON u.EmployeeId = e.Id
                    ORDER BY DisplayName", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var id = reader["Id"]?.ToString() ?? "";
                    var name = reader["DisplayName"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(id))
                        list.Add((id, name));
                }
                if (list.Count > 0) return list;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] GetAllUsers L2 error: {ex.Message}");
            }

            // ── Level 3: Simple query without JOIN ( Employees table may not exist yet ) ──
            try
            {
                list.Clear();
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand("SELECT Id, Username FROM Users ORDER BY Username", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var id = reader["Id"]?.ToString() ?? "";
                    var name = reader["Username"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(id))
                        list.Add((id, name));
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LiveScreen] GetAllUsers L3 error: {ex.Message}");
            }

            return list;
        }
    }
}
