using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FrontOfficeERP.Models
{
    [Table("TaskReplies")]
    public class TaskReply
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        // Which task assignment this reply belongs to
        public int TaskAssignmentId { get; set; }

        // Who wrote the reply (User ID from AspNetUsers / Users table)
        public int ReplyByUserId { get; set; }

        [MaxLength(200)]
        public string ReplyByName { get; set; } = string.Empty;

        [MaxLength(200)]
        public string ReplyByUsername { get; set; } = string.Empty;

        // The reply content - user describes their work/status
        [Required]
        [MaxLength(5000)]
        public string ReplyText { get; set; } = string.Empty;

        // Attachment file path (optional)
        [MaxLength(500)]
        public string? AttachmentPath { get; set; }

        // Status at the time of reply
        [MaxLength(50)]
        public string StatusAtTime { get; set; } = "InProgress";

        // Progress percentage at the time of reply
        public int ProgressAtTime { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation properties
        [ForeignKey("TaskAssignmentId")]
        public TaskAssignment? TaskAssignment { get; set; }
    }
}
