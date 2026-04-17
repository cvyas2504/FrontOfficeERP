using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CashCenterEntry
    {
        public int Id { get; set; }

        [DataType(DataType.Date)]
        public DateTime EntryDate { get; set; }

        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }

        [StringLength(500)]
        public string? Remarks { get; set; }

        public List<CashCenterUserEntry> UserEntries { get; set; } = new();
    }
}
