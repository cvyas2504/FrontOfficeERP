using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class RadiologyTest
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string TestName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? TestCode { get; set; }

        [MaxLength(100)]
        public string? Modality { get; set; } // X-Ray, CT, MRI, Ultrasound, Mammography, DEXA, Fluoroscopy, etc.

        [MaxLength(100)]
        public string? BodyPart { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        [MaxLength(1000)]
        public string? PreparationInstructions { get; set; }

        public bool ContrastRequired { get; set; }

        public int? EstimatedMinutes { get; set; }

        public decimal Charges { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }
    }
}
