using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class ChatMessage
    {
        [Key]
        public int Id { get; set; }
        
        public int SenderId { get; set; }
        
        public int? ReceiverId { get; set; } // null for group chat
        
        [MaxLength(1000)]
        public string Message { get; set; } = string.Empty;
        
        public string MessageType { get; set; } = "Text"; // Text, File
        
        [MaxLength(500)]
        public string? FilePath { get; set; }
        
        [MaxLength(200)]
        public string? FileName { get; set; }
        
        public bool IsRead { get; set; } = false;
        
        public DateTime SentAt { get; set; } = DateTime.Now;
        
        // Navigation
        public ApplicationUser? Sender { get; set; }
        public ApplicationUser? Receiver { get; set; }
    }
}
