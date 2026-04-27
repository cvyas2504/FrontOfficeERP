using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Data;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class ChatController : Controller
    {
        private readonly ChatService _chatService;
        private readonly ApplicationDbContext _context;

        public ChatController(ChatService chatService, ApplicationDbContext context)
        {
            _chatService = chatService;
            _context = context;
        }

        public IActionResult Chat()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetRecentMessages()
        {
            return Json(await _chatService.GetRecentMessagesRaw(100));
        }

        [HttpGet]
        public async Task<IActionResult> GetOnlineUsers()
        {
            return Json(await _chatService.GetActiveUsersRaw());
        }

        // CHAT DIAGNOSTIC — visit /Chat/Diag to see what's failing
        [HttpGet]
        public async Task<IActionResult> Diag()
        {
            var results = new Dictionary<string, object>();
            var conn = _context.Database.GetDbConnection();
            var wasOpen = conn.State == System.Data.ConnectionState.Open;

            try
            {
                if (!wasOpen) await conn.OpenAsync();

                // 1. Check Users table columns
                var usersCols = new List<string>();
                try
                {
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Users' ORDER BY ORDINAL_POSITION";
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync()) usersCols.Add(r.GetString(0));
                    results["usersColumns"] = usersCols;
                }
                catch (Exception ex) { results["usersColumnsError"] = ex.Message; }

                // 2. Check ChatMessages table
                var chatCols = new List<string>();
                try
                {
                    using var cmd2 = conn.CreateCommand();
                    cmd2.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='ChatMessages' ORDER BY ORDINAL_POSITION";
                    using var r2 = await cmd2.ExecuteReaderAsync();
                    while (await r2.ReadAsync()) chatCols.Add(r2.GetString(0));
                    results["chatMessagesColumns"] = chatCols;
                    results["chatMessagesExists"] = true;
                }
                catch (Exception ex) { results["chatMessagesError"] = ex.Message; results["chatMessagesExists"] = false; }

                // 3. Check ChatMessages row count
                try
                {
                    using var cmd3 = conn.CreateCommand();
                    cmd3.CommandText = "SELECT COUNT(1) FROM ChatMessages";
                    results["chatMessagesCount"] = await cmd3.ExecuteScalarAsync();
                }
                catch (Exception ex) { results["chatMessagesCountError"] = ex.Message; }

                // 4. Check Employees table columns
                var empCols = new List<string>();
                try
                {
                    using var cmd4 = conn.CreateCommand();
                    cmd4.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Employees' ORDER BY ORDINAL_POSITION";
                    using var r4 = await cmd4.ExecuteReaderAsync();
                    while (await r4.ReadAsync()) empCols.Add(r4.GetString(0));
                    results["employeesColumns"] = empCols;
                }
                catch (Exception ex) { results["employeesError"] = ex.Message; }

                // 5. Test INSERT into ChatMessages
                try
                {
                    using var cmd5 = conn.CreateCommand();
                    cmd5.CommandText = "INSERT INTO ChatMessages (SenderId, ReceiverId, Message, MessageType, IsRead, SentAt) OUTPUT INSERTED.Id VALUES (0, NULL, '__diag_test__', 'Text', 1, GETDATE())";
                    var testId = await cmd5.ExecuteScalarAsync();
                    results["insertTest"] = $"OK - inserted id={testId}";
                    // Clean up
                    using var cmd6 = conn.CreateCommand();
                    cmd6.CommandText = "DELETE FROM ChatMessages WHERE Message='__diag_test__'";
                    await cmd6.ExecuteNonQueryAsync();
                }
                catch (Exception ex) { results["insertTestError"] = ex.GetBaseException().Message; }

                // 6. Test SELECT from Users
                try
                {
                    using var cmd7 = conn.CreateCommand();
                    cmd7.CommandText = "SELECT TOP 3 Id, Username FROM Users";
                    using var r7 = await cmd7.ExecuteReaderAsync();
                    var users = new List<Dictionary<string, object>>();
                    while (await r7.ReadAsync())
                    {
                        users.Add(new Dictionary<string, object> { { "id", r7[0] }, { "username", r7[1] } });
                    }
                    results["usersSample"] = users;
                }
                catch (Exception ex) { results["usersSampleError"] = ex.GetBaseException().Message; }

                // 7. Test GetActiveUsersRaw
                try
                {
                    var activeUsers = await _chatService.GetActiveUsersRaw();
                    results["activeUsersCount"] = activeUsers.Count;
                    results["activeUsers"] = activeUsers;
                }
                catch (Exception ex) { results["activeUsersError"] = ex.GetBaseException().Message; }
            }
            finally
            {
                if (!wasOpen && conn.State == System.Data.ConnectionState.Open)
                    await conn.CloseAsync();
            }

            return Json(results);
        }

        [HttpGet]
        public async Task<IActionResult> GetPrivateMessages(int user1Id, int user2Id)
        {
            if (user1Id <= 0 || user2Id <= 0)
                return Json(new List<object>());
            return Json(await _chatService.GetPrivateMessagesRaw(user1Id, user2Id, 100));
        }

        // Send message via HTTP API
        [HttpPost]
        [IgnoreAntiforgeryToken] // Required for fetch POST
        public async Task<IActionResult> SendMessageApi([FromBody] SendMessageRequest req)
        {
            try
            {
                Console.WriteLine($"[ChatCtrl] SendMessageApi: senderId={req.SenderId}, receiverId={req.ReceiverId}, len={req.Message?.Length ?? 0}");

                if (req.SenderId <= 0)
                    return Json(new { success = false, error = "Invalid sender. Please log in again." });

                if (string.IsNullOrWhiteSpace(req.Message) && req.MessageType != "File")
                    return Json(new { success = false, error = "Message cannot be empty." });

                var senderExists = await _chatService.UserExists(req.SenderId);
                if (!senderExists)
                    return Json(new { success = false, error = $"Account (Id={req.SenderId}) not found." });

                if (req.ReceiverId.HasValue && req.ReceiverId.Value > 0)
                {
                    var receiverExists = await _chatService.UserExists(req.ReceiverId.Value);
                    if (!receiverExists)
                        return Json(new { success = false, error = $"Recipient (Id={req.ReceiverId.Value}) not found." });
                }

                var formatted = await _chatService.SaveMessageRaw(
                    req.SenderId, req.ReceiverId,
                    req.Message ?? "", req.MessageType ?? "Text",
                    req.MessageType == "File" ? req.Message : null, req.FileName);

                Console.WriteLine($"[ChatCtrl] Message saved OK. id={((dynamic)formatted).id}");
                return Json(new { success = true, message = formatted });
            }
            catch (Exception ex)
            {
                var realMsg = ex.GetBaseException().Message;
                Console.Error.WriteLine($"[ChatCtrl] SendMessageApi ERROR: {realMsg}");
                return Json(new { success = false, error = realMsg });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0) return Json(new { count = 0 });
            var count = await _chatService.GetUnreadCountAsync(userId);
            return Json(new { count });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> MarkAsRead()
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0) return Json(new { success = false });
            await _chatService.MarkAsReadAsync(userId);
            return Json(new { success = true });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> MarkAsReadFromSender([FromBody] MarkReadRequest req)
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0) return Json(new { success = false });
            await _chatService.MarkAsReadFromSenderAsync(userId, req.SenderId);
            return Json(new { success = true });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UploadFile(IFormFile file, int senderId)
        {
            try
            {
                if (file == null || file.Length == 0) return Json(new { success = false, message = "No file." });
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "chat");
                Directory.CreateDirectory(uploads);
                var fn = Guid.NewGuid().ToString() + "_" + file.FileName;
                var fp = Path.Combine(uploads, fn);
                using (var stream = new FileStream(fp, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }
                return Json(new { success = true, fileName = file.FileName, filePath = "/uploads/chat/" + fn });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }

    public class SendMessageRequest
    {
        public int SenderId { get; set; }
        public int? ReceiverId { get; set; }
        public string? Message { get; set; }
        public string? MessageType { get; set; }
        public string? FileName { get; set; }
    }

    public class MarkReadRequest
    {
        public int SenderId { get; set; }
    }
}
