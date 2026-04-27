using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class LabTest
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string TestName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? TestCode { get; set; }

        [MaxLength(100)]
        public string? Category { get; set; } // Haematology, Biochemistry, Microbiology, Serology, Hormones, etc.

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(200)]
        public string? NormalRange { get; set; }

        [MaxLength(50)]
        public string? Unit { get; set; }

        [MaxLength(100)]
        public string? SpecimenType { get; set; } // Blood, Urine, Serum, Plasma, CSF, etc.

        public int? TurnaroundMinutes { get; set; }

        [MaxLength(100)]
        public string? Department { get; set; }

        public decimal Charges { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }
    }
}
