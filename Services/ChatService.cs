using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace FrontOfficeERP.Services
{
    public class ChatService
    {
        private readonly ApplicationDbContext _context;

        public ChatService(ApplicationDbContext context)
        {
            _context = context;
        }

        // ================================================================
        // RAW SQL METHODS — No EF Include/ThenInclude navigation needed
        // Works even if EmployeeId column doesn't exist in Users table
        // ================================================================

        /// <summary>
        /// Save a chat message using raw SQL. Returns formatted object ready for SignalR broadcast.
        /// </summary>
        public async Task<object> SaveMessageRaw(int senderId, int? receiverId, string message, string messageType, string? filePath, string? fileName)
        {
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO ChatMessages (SenderId, ReceiverId, Message, MessageType, FilePath, FileName, IsRead, SentAt)
                    OUTPUT INSERTED.Id, INSERTED.SentAt
                    VALUES (@senderId, @receiverId, @message, @messageType, @filePath, @fileName, 0, GETDATE())";

                AddParam(cmd, "@senderId", senderId);
                AddParam(cmd, "@receiverId", (object?)receiverId ?? DBNull.Value);
                AddParam(cmd, "@message", (message ?? "").Length > 2000 ? (message ?? "").Substring(0, 2000) : (message ?? ""));
                AddParam(cmd, "@messageType", messageType ?? "Text");
                AddParam(cmd, "@filePath", string.IsNullOrEmpty(filePath) ? DBNull.Value : filePath);
                AddParam(cmd, "@fileName", string.IsNullOrEmpty(fileName) ? DBNull.Value : fileName);

                using var reader = await cmd.ExecuteReaderAsync();
                await reader.ReadAsync();
                var msgId = reader.GetInt32(0);
                var sentAt = reader.GetDateTime(1);
                await reader.CloseAsync();

                // Get sender name
                string sUser = "", sName = "";
                try
                {
                    using var cmd2 = conn.CreateCommand();
                    cmd2.CommandText = @"
                        SELECT TOP 1 u.Username,
                            ISNULL(e.FullName, u.Username) AS DisplayName
                        FROM Users u
                        LEFT JOIN Employees e ON u.EmployeeId = e.Id
                        WHERE u.Id = @id";
                    AddParam(cmd2, "@id", senderId);
                    using var r2 = await cmd2.ExecuteReaderAsync();
                    if (await r2.ReadAsync()) { sUser = r2.GetString(0); sName = r2.GetString(1); }
                }
                catch (Exception ex)
                {
                    // If LEFT JOIN fails (column doesn't exist), just use Username
                    Console.WriteLine($"[ChatService] Sender name query fallback: {ex.Message}");
                    using var cmd2b = conn.CreateCommand();
                    cmd2b.CommandText = "SELECT TOP 1 Username FROM Users WHERE Id = @id";
                    AddParam(cmd2b, "@id", senderId);
                    using var r2b = await cmd2b.ExecuteReaderAsync();
                    if (await r2b.ReadAsync()) { sUser = r2b.GetString(0); sName = r2b.GetString(0); }
                }

                // Get receiver name (if private message)
                string rUser = "", rName = "";
                if (receiverId.HasValue && receiverId.Value > 0)
                {
                    try
                    {
                        using var cmd3 = conn.CreateCommand();
                        cmd3.CommandText = @"
                            SELECT TOP 1 u.Username,
                                ISNULL(e.FullName, u.Username) AS DisplayName
                            FROM Users u
                            LEFT JOIN Employees e ON u.EmployeeId = e.Id
                            WHERE u.Id = @id";
                        AddParam(cmd3, "@id", receiverId.Value);
                        using var r3 = await cmd3.ExecuteReaderAsync();
                        if (await r3.ReadAsync()) { rUser = r3.GetString(0); rName = r3.GetString(1); }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[ChatService] Receiver name query fallback: {ex.Message}");
                        using var cmd3b = conn.CreateCommand();
                        cmd3b.CommandText = "SELECT TOP 1 Username FROM Users WHERE Id = @id";
                        AddParam(cmd3b, "@id", receiverId.Value);
                        using var r3b = await cmd3b.ExecuteReaderAsync();
                        if (await r3b.ReadAsync()) { rUser = r3b.GetString(0); rName = r3b.GetString(0); }
                    }
                }

                return new
                {
                    id = msgId,
                    senderId = senderId,
                    receiverId = receiverId,
                    message = message ?? "",
                    messageType = messageType ?? "Text",
                    filePath = filePath,
                    fileName = fileName,
                    isRead = false,
                    sentAt = sentAt.ToString("o"),
                    sender = new { username = sUser, fullName = sName },
                    receiver = new { username = rUser, fullName = rName }
                };
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
        }

        /// <summary>
        /// Get recent messages using raw SQL.
        /// </summary>
        public async Task<List<object>> GetRecentMessagesRaw(int count = 100)
        {
            var results = new List<object>();
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT TOP (@n)
                        cm.Id, cm.SenderId, cm.ReceiverId, cm.Message, cm.MessageType,
                        cm.FilePath, cm.FileName, cm.IsRead, cm.SentAt,
                        su.Username,
                        ISNULL(se.FullName, su.Username),
                        ISNULL(ru.Username, ''),
                        ISNULL(re.FullName, ru.Username)
                    FROM ChatMessages cm
                    LEFT JOIN Users su ON cm.SenderId = su.Id
                    LEFT JOIN Employees se ON su.EmployeeId = se.Id
                    LEFT JOIN Users ru ON cm.ReceiverId = ru.Id
                    LEFT JOIN Employees re ON ru.EmployeeId = re.Id
                    ORDER BY cm.SentAt DESC";
                AddParam(cmd, "@n", count);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    results.Add(new
                    {
                        id = reader.GetInt32(0),
                        senderId = reader.GetInt32(1),
                        receiverId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2),
                        message = reader.GetString(3),
                        messageType = reader.GetString(4),
                        filePath = reader.IsDBNull(5) ? null : reader.GetString(5),
                        fileName = reader.IsDBNull(6) ? null : reader.GetString(6),
                        isRead = reader.GetBoolean(7),
                        sentAt = reader.GetDateTime(8).ToString("o"),
                        sender = new { username = reader.GetString(9), fullName = reader.GetString(10) },
                        receiver = new { username = reader.IsDBNull(11) ? "" : reader.GetString(11), fullName = reader.IsDBNull(12) ? "" : reader.GetString(12) }
                    });
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] GetRecentMessagesRaw ERROR: {ex.Message}");
                if (ex.InnerException != null)
                    Console.Error.WriteLine($"[ChatService] Inner: {ex.InnerException.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
            results.Reverse();
            return results;
        }

        /// <summary>
        /// Get private messages using raw SQL.
        /// </summary>
        public async Task<List<object>> GetPrivateMessagesRaw(int user1Id, int user2Id, int count = 100)
        {
            var results = new List<object>();
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT TOP (@n)
                        cm.Id, cm.SenderId, cm.ReceiverId, cm.Message, cm.MessageType,
                        cm.FilePath, cm.FileName, cm.IsRead, cm.SentAt,
                        su.Username, ISNULL(se.FullName, su.Username),
                        ISNULL(ru.Username, ''), ISNULL(re.FullName, ru.Username)
                    FROM ChatMessages cm
                    LEFT JOIN Users su ON cm.SenderId = su.Id
                    LEFT JOIN Employees se ON su.EmployeeId = se.Id
                    LEFT JOIN Users ru ON cm.ReceiverId = ru.Id
                    LEFT JOIN Employees re ON ru.EmployeeId = re.Id
                    WHERE (cm.SenderId = @u1 AND cm.ReceiverId = @u2)
                       OR (cm.SenderId = @u2 AND cm.ReceiverId = @u1)
                    ORDER BY cm.SentAt DESC";
                AddParam(cmd, "@n", count);
                AddParam(cmd, "@u1", user1Id);
                AddParam(cmd, "@u2", user2Id);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    results.Add(new
                    {
                        id = reader.GetInt32(0),
                        senderId = reader.GetInt32(1),
                        receiverId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2),
                        message = reader.GetString(3),
                        messageType = reader.GetString(4),
                        filePath = reader.IsDBNull(5) ? null : reader.GetString(5),
                        fileName = reader.IsDBNull(6) ? null : reader.GetString(6),
                        isRead = reader.GetBoolean(7),
                        sentAt = reader.GetDateTime(8).ToString("o"),
                        sender = new { username = reader.GetString(9), fullName = reader.GetString(10) },
                        receiver = new { username = reader.IsDBNull(11) ? "" : reader.GetString(11), fullName = reader.IsDBNull(12) ? "" : reader.GetString(12) }
                    });
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] GetPrivateMessagesRaw ERROR: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
            results.Reverse();
            return results;
        }

        /// <summary>
        /// Get all active users using raw SQL.
        /// </summary>
        public async Task<List<object>> GetActiveUsersRaw()
        {
            var results = new List<object>();
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT u.Id, u.Username, ISNULL(e.FullName, u.Username)
                    FROM Users u
                    LEFT JOIN Employees e ON u.EmployeeId = e.Id
                    WHERE u.IsActive = 1";

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    results.Add(new
                    {
                        id = reader.GetInt32(0),
                        username = reader.GetString(1),
                        fullName = reader.GetString(2)
                    });
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] GetActiveUsersRaw ERROR: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
            return results;
        }

        /// <summary>
        /// Check if user exists and is active.
        /// </summary>
        public async Task<bool> UserExists(int userId)
        {
            try
            {
                return await _context.Users.AnyAsync(u => u.Id == userId && u.IsActive);
            }
            catch (Exception ex)
            {
                // Fallback to raw SQL if EF fails
                Console.WriteLine($"[ChatService] UserExists EF fallback to raw SQL: {ex.Message}");
                var conn = _context.Database.GetDbConnection();
                var wasOpen = conn.State == System.Data.ConnectionState.Open;
                try
                {
                    if (!wasOpen) await conn.OpenAsync();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT COUNT(1) FROM Users WHERE Id = @id AND IsActive = 1";
                    AddParam(cmd, "@id", userId);
                    var result = await cmd.ExecuteScalarAsync();
                    return Convert.ToInt32(result) > 0;
                }
                finally
                {
                    if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                        await conn.CloseAsync();
                }
            }
        }

        /// <summary>
        /// Get unread message count for a specific user.
        /// </summary>
        public async Task<int> GetUnreadCountAsync(int userId)
        {
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(1) FROM ChatMessages WHERE ReceiverId = @userId AND IsRead = 0";
                AddParam(cmd, "@userId", userId);
                var result = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(result);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] GetUnreadCountAsync ERROR: {ex.Message}");
                return 0;
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
        }

        /// <summary>
        /// Get unread message count for all users (for admin broadcast).
        /// </summary>
        public async Task<Dictionary<int, int>> GetAllUnreadCountsAsync()
        {
            var result = new Dictionary<int, int>();
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT ReceiverId, COUNT(1) FROM ChatMessages WHERE ReceiverId IS NOT NULL AND IsRead = 0 GROUP BY ReceiverId";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    result[reader.GetInt32(0)] = reader.GetInt32(1);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] GetAllUnreadCountsAsync ERROR: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
            return result;
        }

        /// <summary>
        /// Mark all messages as read for a specific user.
        /// </summary>
        public async Task MarkAsReadAsync(int userId)
        {
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE ChatMessages SET IsRead = 1 WHERE ReceiverId = @userId AND IsRead = 0";
                AddParam(cmd, "@userId", userId);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] MarkAsReadAsync ERROR: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
        }

        /// <summary>
        /// Mark messages as read from a specific sender for a user (used in private chat view).
        /// </summary>
        public async Task MarkAsReadFromSenderAsync(int userId, int senderId)
        {
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;
            try
            {
                if (!wasOpen) await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE ChatMessages SET IsRead = 1 WHERE ReceiverId = @userId AND SenderId = @senderId AND IsRead = 0";
                AddParam(cmd, "@userId", userId);
                AddParam(cmd, "@senderId", senderId);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ChatService] MarkAsReadFromSenderAsync ERROR: {ex.Message}");
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }
        }

        // Helper
        private static void AddParam(DbCommand cmd, string name, object value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
    }
}
