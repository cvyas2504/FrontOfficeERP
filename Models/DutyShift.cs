using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class DutyShift
    {
        [Key]
        public int Id { get; set; }
        
        [Required, MaxLength(50)]
        public string ShiftName { get; set; } = string.Empty;
        
        [Required, MaxLength(10)]
        public string StartTime { get; set; } = string.Empty; // e.g. "08:00"
        
        [Required, MaxLength(10)]
        public string EndTime { get; set; } = string.Empty; // e.g. "16:00"
        
        [MaxLength(50)]
        public string DisplayText { get; set; } = string.Empty; // e.g. "8 TO 4"
        
        public string ShiftType { get; set; } = "General"; // Morning, Evening, Night, General
        
        public bool IsActive { get; set; } = true;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation
        public ICollection<Employee>? Employees { get; set; }
    }
}
