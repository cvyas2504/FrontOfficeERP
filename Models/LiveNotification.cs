using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class LiveNotification
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(1000)]
        public string Message { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Priority { get; set; } // "info", "success", "warning", "danger"

        public bool IsActive { get; set; } = true;

        [MaxLength(100)]
        public string? PostedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? ExpiresAt { get; set; }
    }
}
