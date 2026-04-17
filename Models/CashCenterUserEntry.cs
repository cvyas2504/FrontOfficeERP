using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CashCenterUserEntry
    {
        public int Id { get; set; }

        public int CashCenterEntryId { get; set; }
        public CashCenterEntry? CashCenterEntry { get; set; }

        [Required]
        [StringLength(100)]
        public string StaffName { get; set; } = "";

        // OPD
        public decimal OpdReceipts { get; set; }
        public decimal OpdCash { get; set; }
        public decimal OpdDiscount { get; set; }
        public decimal OpdRefund { get; set; }

        // IPD
        public decimal IpdReceipts { get; set; }
        public decimal IpdCash { get; set; }
        public decimal IpdDiscount { get; set; }
        public decimal IpdRefund { get; set; }

        // Payment Modes
        public decimal Cash { get; set; }
        public decimal ChequeDD { get; set; }
        public decimal CardDC { get; set; }
        public decimal Paytm { get; set; }
        public decimal TransferAC { get; set; }
        public decimal TransferHO { get; set; }
        public decimal Total { get; set; }

        // Denominations
        public int Denom2000 { get; set; }
        public int Denom500 { get; set; }
        public int Denom200 { get; set; }
        public int Denom100 { get; set; }
        public int Denom50 { get; set; }
        public int Denom20 { get; set; }
        public int Denom10 { get; set; }
        public int Denom5 { get; set; }
        public int Denom1 { get; set; }
        public decimal DenominationTotal { get; set; }
    }
}
