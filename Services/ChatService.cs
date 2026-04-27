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

                // Truncate message to fit NVARCHAR(2000)
                var safeMessage = (message ?? "").Length > 2000 ? (message ?? "").Substring(0, 2000) : (message ?? "");

                int msgId = 0;
                DateTime sentAt = DateTime.Now;

                // ===== LEVEL 1: Full INSERT with OUTPUT =====
                try
                {
                    using var cmd1 = conn.CreateCommand();
                    cmd1.CommandText = @"
                        INSERT INTO ChatMessages (SenderId, ReceiverId, Message, MessageType, FilePath, FileName, IsRead, SentAt)
                        OUTPUT INSERTED.Id, INSERTED.SentAt
                        VALUES (@senderId, @receiverId, @message, @messageType, @filePath, @fileName, 0, GETDATE())";
                    AddParam(cmd1, "@senderId", senderId);
                    AddParam(cmd1, "@receiverId", (object?)receiverId ?? DBNull.Value);
                    AddParam(cmd1, "@message", safeMessage);
                    AddParam(cmd1, "@messageType", messageType ?? "Text");
                    AddParam(cmd1, "@filePath", string.IsNullOrEmpty(filePath) ? DBNull.Value : filePath);
                    AddParam(cmd1, "@fileName", string.IsNullOrEmpty(fileName) ? DBNull.Value : fileName);
                    using var reader1 = await cmd1.ExecuteReaderAsync();
                    if (await reader1.ReadAsync())
                    {
                        msgId = reader1.GetInt32(0);
                        sentAt = reader1.GetDateTime(1);
                    }
                    await reader1.CloseAsync();
                }
                catch (Exception ex1)
                {
                    Console.WriteLine($"[ChatService] SaveMessageRaw L1 fallback: {ex1.Message}");

                    // ===== LEVEL 2: INSERT without FilePath/FileName columns =====
                    try
                    {
                        using var cmd2 = conn.CreateCommand();
                        cmd2.CommandText = @"
                            INSERT INTO ChatMessages (SenderId, ReceiverId, Message, MessageType, IsRead, SentAt)
                            OUTPUT INSERTED.Id, INSERTED.SentAt
                            VALUES (@senderId, @receiverId, @message, @messageType, 0, GETDATE())";
                        AddParam(cmd2, "@senderId", senderId);
                        AddParam(cmd2, "@receiverId", (object?)receiverId ?? DBNull.Value);
                        AddParam(cmd2, "@message", safeMessage);
                        AddParam(cmd2, "@messageType", messageType ?? "Text");
                        using var reader2 = await cmd2.ExecuteReaderAsync();
                        if (await reader2.ReadAsync())
                        {
                            msgId = reader2.GetInt32(0);
                            sentAt = reader2.GetDateTime(1);
                        }
                        await reader2.CloseAsync();
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"[ChatService] SaveMessageRaw L2 fallback: {ex2.Message}");

                        // ===== LEVEL 3: Minimal INSERT (SenderId, Message only) + GETDATE() select =====
                        try
                        {
                            using var cmd3 = conn.CreateCommand();
                            cmd3.CommandText = @"
                                INSERT INTO ChatMessages (SenderId, ReceiverId, Message)
                                VALUES (@senderId, @receiverId, @message)";
                            AddParam(cmd3, "@senderId", senderId);
                            AddParam(cmd3, "@receiverId", (object?)receiverId ?? DBNull.Value);
                            AddParam(cmd3, "@message", safeMessage);
                            await cmd3.ExecuteNonQueryAsync();

                            using var cmd3b = conn.CreateCommand();
                            cmd3b.CommandText = "SELECT TOP 1 Id, SentAt FROM ChatMessages WHERE SenderId = @senderId ORDER BY Id DESC";
                            AddParam(cmd3b, "@senderId", senderId);
                            using var reader3b = await cmd3b.ExecuteReaderAsync();
                            if (await reader3b.ReadAsync())
                            {
                                msgId = reader3b.GetInt32(0);
                                try { sentAt = reader3b.GetDateTime(1); } catch { sentAt = DateTime.Now; }
                            }
                            await reader3b.CloseAsync();
                        }
                        catch (Exception ex3)
                        {
                            Console.WriteLine($"[ChatService] SaveMessageRaw L3 fallback: {ex3.Message}");

                            // ===== LEVEL 4: Auto-create table if missing =====
                            try
                            {
                                using var cmd4 = conn.CreateCommand();
                                cmd4.CommandText = @"
                                    IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='ChatMessages')
                                    BEGIN
                                        CREATE TABLE [dbo].[ChatMessages](
                                            Id INT IDENTITY(1,1) PRIMARY KEY,
                                            SenderId INT NOT NULL,
                                            ReceiverId INT NULL,
                                            Message NVARCHAR(2000) NOT NULL DEFAULT '',
                                            MessageType NVARCHAR(50) NOT NULL DEFAULT 'Text',
                                            FilePath NVARCHAR(500) NULL,
                                            FileName NVARCHAR(200) NULL,
                                            IsRead BIT NOT NULL DEFAULT 0,
                                            SentAt DATETIME NOT NULL DEFAULT GETDATE()
                                        );
                                    END
                                    INSERT INTO ChatMessages (SenderId, ReceiverId, Message, MessageType, IsRead, SentAt)
                                    VALUES (@senderId, @receiverId, @message, @messageType, 0, GETDATE());
                                    SELECT SCOPE_IDENTITY();";
                                AddParam(cmd4, "@senderId", senderId);
                                AddParam(cmd4, "@receiverId", (object?)receiverId ?? DBNull.Value);
                                AddParam(cmd4, "@message", safeMessage);
                                AddParam(cmd4, "@messageType", messageType ?? "Text");
                                var idResult = await cmd4.ExecuteScalarAsync();
                                if (idResult != null) msgId = Convert.ToInt32(idResult);
                            }
                            catch (Exception ex4)
                            {
                                Console.Error.WriteLine($"[ChatService] SaveMessageRaw ALL LEVELS FAILED: {ex4.GetBaseException().Message}");
                                throw new Exception("Could not save message. Table may not exist or columns are wrong. Error: " + ex4.GetBaseException().Message);
                            }
                        }
                    }
                }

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
                    Console.WriteLine($"[ChatService] Sender name fallback: {ex.Message}");
                    try
                    {
                        using var cmd2b = conn.CreateCommand();
                        cmd2b.CommandText = "SELECT TOP 1 Username FROM Users WHERE Id = @id";
                        AddParam(cmd2b, "@id", senderId);
                        using var r2b = await cmd2b.ExecuteReaderAsync();
                        if (await r2b.ReadAsync()) { sUser = r2b.GetString(0); sName = r2b.GetString(0); }
                    } catch { }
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
                        Console.WriteLine($"[ChatService] Receiver name fallback: {ex.Message}");
                        try
                        {
                            using var cmd3b = conn.CreateCommand();
                            cmd3b.CommandText = "SELECT TOP 1 Username FROM Users WHERE Id = @id";
                            AddParam(cmd3b, "@id", receiverId.Value);
                            using var r3b = await cmd3b.ExecuteReaderAsync();
                            if (await r3b.ReadAsync()) { rUser = r3b.GetString(0); rName = r3b.GetString(0); }
                        } catch { }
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
                    sentAt = DateTime.SpecifyKind(sentAt, DateTimeKind.Local).ToString("o"),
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
                        sentAt = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Local).ToString("o"),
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
                        sentAt = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Local).ToString("o"),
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

                // Level 1: With IsActive filter and Employee JOIN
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
            catch (Exception ex1)
            {
                // Level 2: Without IsActive (column might not exist)
                Console.Error.WriteLine($"[ChatService] GetActiveUsersRaw L1 fallback: {ex1.Message}");
                try
                {
                    if (!wasOpen) await conn.OpenAsync();
                    using var cmd2 = conn.CreateCommand();
                    cmd2.CommandText = @"
                        SELECT u.Id, u.Username, ISNULL(e.FullName, u.Username)
                        FROM Users u
                        LEFT JOIN Employees e ON u.EmployeeId = e.Id";

                    using var reader2 = await cmd2.ExecuteReaderAsync();
                    while (await reader2.ReadAsync())
                    {
                        results.Add(new
                        {
                            id = reader2.GetInt32(0),
                            username = reader2.GetString(1),
                            fullName = reader2.GetString(2)
                        });
                    }
                }
                catch (Exception ex2)
                {
                    // Level 3: Without Employee JOIN (EmployeeId column might not exist)
                    Console.Error.WriteLine($"[ChatService] GetActiveUsersRaw L2 fallback: {ex2.Message}");
                    try
                    {
                        if (!wasOpen) await conn.OpenAsync();
                        using var cmd3 = conn.CreateCommand();
                        cmd3.CommandText = "SELECT u.Id, u.Username, u.Username FROM Users u";

                        using var reader3 = await cmd3.ExecuteReaderAsync();
                        while (await reader3.ReadAsync())
                        {
                            results.Add(new
                            {
                                id = reader3.GetInt32(0),
                                username = reader3.GetString(1),
                                fullName = reader3.GetString(2)
                            });
                        }
                    }
                    catch (Exception ex3)
                    {
                        Console.Error.WriteLine($"[ChatService] GetActiveUsersRaw L3 fallback ERROR: {ex3.Message}");
                    }
                    finally
                    {
                        if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                            await conn.CloseAsync();
                    }
                }
                finally
                {
                    if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                        await conn.CloseAsync();
                }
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
            // Level 1: EF Core with IsActive
            try
            {
                return await _context.Users.AnyAsync(u => u.Id == userId && u.IsActive);
            }
            catch (Exception ex1)
            {
                // Level 2: Raw SQL with IsActive column
                Console.WriteLine($"[ChatService] UserExists EF fallback to raw SQL: {ex1.Message}");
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
                catch (Exception ex2)
                {
                    // Level 3: Raw SQL without IsActive column (table might not have it)
                    Console.WriteLine($"[ChatService] UserExists fallback without IsActive: {ex2.Message}");
                    try
                    {
                        if (!wasOpen) await conn.OpenAsync();
                        using var cmd3 = conn.CreateCommand();
                        cmd3.CommandText = "SELECT COUNT(1) FROM Users WHERE Id = @id";
                        AddParam(cmd3, "@id", userId);
                        var result3 = await cmd3.ExecuteScalarAsync();
                        return Convert.ToInt32(result3) > 0;
                    }
                    finally
                    {
                        if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                            await conn.CloseAsync();
                    }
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
