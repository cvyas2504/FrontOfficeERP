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
