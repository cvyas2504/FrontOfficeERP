using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FrontOfficeERP.Models
{
    public class AdvanceAmountEntry
    {
        public int Id { get; set; }

        [Display(Name = "Date")]
        [DataType(DataType.Date)]
        public DateTime AdvanceDate { get; set; }

        [Display(Name = "Advance Amount")]
        public decimal Amount { get; set; }

        public int CashReportId { get; set; }
    }
}
