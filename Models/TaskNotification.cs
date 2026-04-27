using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FrontOfficeERP.Models
{
    [Table("TaskNotifications")]
    public class TaskNotification
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        // Who receives the notification
        public int AssignedToUserId { get; set; }

        [MaxLength(200)]
        public string AssignedToUsername { get; set; } = string.Empty;

        [MaxLength(200)]
        public string AssignedToName { get; set; } = string.Empty;

        // Who created/sent the notification
        public int CreatedByUserId { get; set; }

        [MaxLength(200)]
        public string CreatedByUsername { get; set; } = string.Empty;

        [MaxLength(200)]
        public string CreatedByName { get; set; } = string.Empty;

        // Task details
        [MaxLength(100)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string Description { get; set; } = string.Empty;

        // Notification type: TaskAssigned, TaskUpdated, TaskCompleted, TaskOverdue, TaskReminder
        [MaxLength(50)]
        public string NotificationType { get; set; } = "TaskAssigned";

        // Priority: Low, Medium, High, Urgent
        [MaxLength(20)]
        public string Priority { get; set; } = "Medium";

        // Related module
        [MaxLength(100)]
        public string Module { get; set; } = "General";

        // Related entity URL (e.g., /Task/Details/5)
        [MaxLength(500)]
        public string ActionUrl { get; set; } = string.Empty;

        // Due date for task
        public DateTime? DueDate { get; set; }

        // Status
        public bool IsRead { get; set; } = false;

        public DateTime? ReadAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation
        public ApplicationUser? AssignedToUser { get; set; }
        public ApplicationUser? CreatedByUser { get; set; }
    }
}
