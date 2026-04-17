using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CompanyMaster
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(200), Display(Name = "Company Name")]
        public string CompanyName { get; set; } = string.Empty;

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Sort Order")]
        public int SortOrder { get; set; } = 0;

        [MaxLength(500)]
        public string? Remarks { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string? CreatedBy { get; set; }
    }
}
