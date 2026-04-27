using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class TaskMaster
    {
        [Key]
        public int Id { get; set; }
        
        [Required, MaxLength(200)]
        public string TaskName { get; set; } = string.Empty;
        
        [Required, MaxLength(2000)]
        public string Description { get; set; } = string.Empty;
        
        [MaxLength(100)]
        public string? Category { get; set; }
        
        public int Priority { get; set; } = 1; // 1=Low, 2=Medium, 3=High
        
        public bool IsActive { get; set; } = true;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation
        public ICollection<TaskAssignment>? TaskAssignments { get; set; }
    }
}
