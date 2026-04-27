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
                // Check if already exists
                using var checkCmd = new SqlCommand(
                    "SELECT COUNT(*) FROM LiveScreenAccess WHERE UserId = @UserId", conn);
                checkCmd.Parameters.AddWithValue("@UserId", userId);
                var exists = (int)await checkCmd.ExecuteScalarAsync() > 0;

                if (exists)
                {
                    // Update existing
                    using var updateCmd = new SqlCommand(
                        "UPDATE LiveScreenAccess SET CanUpload = 1, GrantedBy = @GrantedBy, GrantedAt = GETDATE() WHERE UserId = @UserId", conn);
                    updateCmd.Parameters.AddWithValue("@UserId", userId);
                    updateCmd.Parameters.AddWithValue("@GrantedBy", grantedBy);
                    await updateCmd.ExecuteNonQueryAsync();
                }
                else
                {
                    // Insert new
                    using var insertCmd = new SqlCommand(
                        "INSERT INTO LiveScreenAccess (UserId, UserName, CanUpload, GrantedBy) VALUES (@UserId, @UserName, 1, @GrantedBy)", conn);
                    insertCmd.Parameters.AddWithValue("@UserId", userId);
                    insertCmd.Parameters.AddWithValue("@UserName", userName);
                    insertCmd.Parameters.AddWithValue("@GrantedBy", grantedBy);
                    await insertCmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch { return false; }
        }

        public async Task<bool> RevokeAccessAsync(int id)
        {
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand("DELETE FROM LiveScreenAccess WHERE Id = @Id", conn);
                cmd.Parameters.AddWithValue("@Id", id);
                await cmd.ExecuteNonQueryAsync();
                return true;
            }
            catch { return false; }
        }

        // ─── USERS LIST (for admin to pick) ────────────────

        public async Task<List<(string Id, string Name)>> GetAllUsersAsync()
        {
            var list = new List<(string, string)>();
            try
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    "SELECT Id, EmployeeName FROM Employees ORDER BY EmployeeName", conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var id = reader["Id"]?.ToString() ?? "";
                    var name = reader["EmployeeName"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(id))
                        list.Add((id, name));
                }
            }
            catch { }
            return list;
        }
    }
}
