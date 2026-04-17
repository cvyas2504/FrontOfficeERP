using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class DutyRoster
    {
        [Key]
        public int Id { get; set; }
        
        public int EmployeeId { get; set; }
        
        public int DutyShiftId { get; set; }
        
        public DateTime RosterDate { get; set; }
        
        [MaxLength(20)]
        public string Status { get; set; } = "Working"; // Working, Off, Leave
        
        public string? Notes { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        
        // Navigation
        public Employee? Employee { get; set; }
        public DutyShift? DutyShift { get; set; }
    }
}
