using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class TaskAssignment
    {
        [Key]
        public int Id { get; set; }
        
        public int TaskMasterId { get; set; }
        
        public int EmployeeId { get; set; }
        
        public int? AssignedBy { get; set; } // User Id who assigned
        
        public DateTime AssignedDate { get; set; } = DateTime.Now;
        
        public DateTime? DueDate { get; set; }
        
        public int Progress { get; set; } = 0; // 0-100
        
        [MaxLength(50)]
        public string Status { get; set; } = "Pending"; // Pending, InProgress, Completed, Overdue
        
        [MaxLength(500)]
        public string? Remarks { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        
        // Navigation
        public TaskMaster? TaskMaster { get; set; }
        public Employee? Employee { get; set; }
        public ApplicationUser? AssignedByUser { get; set; }
    }
}
