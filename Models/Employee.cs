using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class Employee
    {
        [Key]
        public int Id { get; set; }
        
        [Required, MaxLength(100)]
        public string FullName { get; set; } = string.Empty;
        
        [Required, MaxLength(50)]
        public string EmployeeCode { get; set; } = string.Empty;
        
        [Required, MaxLength(100)]
        public string Designation { get; set; } = string.Empty;
        
        [Required, MaxLength(100)]
        public string Department { get; set; } = string.Empty;
        
        [MaxLength(20)]
        public string? Phone { get; set; }
        
        [MaxLength(256)]
        public string? Email { get; set; }
        
        public DateTime DateOfJoining { get; set; } = DateTime.Now;
        
        public int? DutyShiftId { get; set; }
        
        public bool IsActive { get; set; } = true;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation
        public DutyShift? DutyShift { get; set; }
        public ICollection<TaskAssignment>? TaskAssignments { get; set; }
    }
}
