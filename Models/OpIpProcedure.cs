using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class OpIpProcedure
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string ProcedureName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? ProcedureCode { get; set; }

        [MaxLength(20)]
        public string? ProcedureType { get; set; } // OP, IP, Both

        [MaxLength(100)]
        public string? Category { get; set; } // Surgical, Diagnostic, Therapeutic, Minor, Major, etc.

        [MaxLength(100)]
        public string? Department { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        [MaxLength(500)]
        public string? PreRequisites { get; set; }

        [MaxLength(100)]
        public string? AnaesthesiaType { get; set; } // Local, General, Spinal, Sedation, None

        public bool TheatreRequired { get; set; }

        public int? EstimatedMinutes { get; set; }

        public decimal BaseCharges { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }
    }
}
