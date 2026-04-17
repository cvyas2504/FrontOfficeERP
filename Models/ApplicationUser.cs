using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class ApplicationUser
    {
        [Key]
        public int Id { get; set; }
        
        [Required, MaxLength(50)]
        public string Username { get; set; } = string.Empty;
        
        [Required, MaxLength(256)]
        public string PasswordHash { get; set; } = string.Empty;
        
        [Required, MaxLength(100)]
        public string Email { get; set; } = string.Empty;
        
        [MaxLength(20)]
        public string? Phone { get; set; }
        
        public int? EmployeeId { get; set; }
        
        /// <summary>
        /// IsAdmin flag — true for user Id=1 (default admin). No roles used.
        /// </summary>
        public bool IsAdmin { get; set; } = false;
        
        public bool IsActive { get; set; } = true;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        public DateTime? LastLogin { get; set; }
        
        // Navigation
        public Employee? Employee { get; set; }
        public List<UserModuleAccess> ModuleAccesses { get; set; } = new();
    }
}
