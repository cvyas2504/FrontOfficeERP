using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CashCounterPaymentMode
    {
        public int Id { get; set; }

        [Display(Name = "Payment Mode")]
        [StringLength(50)]
        public string ModeName { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        public int CashReportId { get; set; }
    }
}
