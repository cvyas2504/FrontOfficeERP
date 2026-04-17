using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CashCounterReportViewModel
    {
        [Display(Name = "Report Date")]
        [DataType(DataType.Date)]
        public DateTime ReportDate { get; set; }

        // === OPD Side ===
        [Display(Name = "OPD Collection")]
        public decimal OpdCollection { get; set; }

        [Display(Name = "OP DISCOUNT")]
        public decimal OpDiscount { get; set; }

        [Display(Name = "OP REFUND")]
        public decimal OpRefund { get; set; }

        [Display(Name = "OP OUTSTAND")]
        public decimal OpOutstand { get; set; }

        [Display(Name = "OP OUTSTAND DIS.")]
        public decimal OpOutstandDis { get; set; }

        [Display(Name = "OP OUTSTAND REC.")]
        public decimal OpOutstandRec { get; set; }

        [Display(Name = "OPD CASH")]
        public decimal OpdCash => OpdCollection - OpDiscount - OpRefund - OpOutstand + OpOutstandRec;

        // === IPD Side ===
        [Display(Name = "IP Collection")]
        public decimal IpCollection { get; set; }

        [Display(Name = "IP DISCOUNT")]
        public decimal IpDiscount { get; set; }

        [Display(Name = "IP REFUND")]
        public decimal IpRefund { get; set; }

        [Display(Name = "IP OUTSTAND")]
        public decimal IpOutstand { get; set; }

        [Display(Name = "IP OUTSTAND DIS.")]
        public decimal IpOutstandDis { get; set; }

        [Display(Name = "IP OUTSTAND REC.")]
        public decimal IpOutstandRec { get; set; }

        [Display(Name = "IPD CASH")]
        public decimal IpdCash => IpCollection - IpDiscount - IpRefund - IpOutstand + IpOutstandRec;

        // === TPA ===
        [Display(Name = "TPA AMOUNT")]
        public decimal TpaAmount { get; set; }

        // === Totals ===
        [Display(Name = "NET AMOUNT")]
        public decimal NetAmount => OpdCash + IpdCash + TpaAmount;

        // === Section E - Deductions ===
        [Display(Name = "BY CARD/PAYTM")]
        public decimal CardPaytm { get; set; }

        [Display(Name = "NEFT/IMPS/RTGS")]
        public decimal NeftImpsRtgs { get; set; }

        [Display(Name = "CHEQUE")]
        public decimal Cheque { get; set; }

        [Display(Name = "IMPS REFUND")]
        public decimal ImpsRefund { get; set; }

        [Display(Name = "TPA FUND")]
        public decimal TpaFund { get; set; }

        [Display(Name = "TRANSFER TO A/C")]
        public decimal TransferToAccount { get; set; }

        [Display(Name = "TRANSFER TO HO")]
        public decimal TransferToHo { get; set; }

        [Display(Name = "NET CASH AMOUNT")]
        public decimal NetCashAmount => NetAmount - CardPaytm - NeftImpsRtgs - Cheque - ImpsRefund - TransferToAccount - TransferToHo - TpaFund;

        // === Short / Advance / Balance ===
        [Display(Name = "SHORT AMOUNT")]
        public decimal ShortAmount { get; set; }

        [Display(Name = "BALANCE AMOUNT")]
        public decimal BalanceAmount { get; set; }

        // === Company Wise Outstanding ===
        public List<CompanyOutstanding> CompanyOutstandings { get; set; } = new();

        // === Advance Amount Entries (date + amount rows) ===
        public List<AdvanceAmountEntry> AdvanceAmounts { get; set; } = new();

        // === Payment Mode Summary (IMPS, OP PAYTM, IP PAYTM) ===
        public decimal ImpsAmount { get; set; }
        public decimal OpPaytmAmount { get; set; }
        public decimal IpPaytmAmount { get; set; }
        [Display(Name = "PAYTM TOTAL")]
        public decimal PaytmTotal => ImpsAmount + OpPaytmAmount + IpPaytmAmount;

        // === Extra Advance (hidden row 31 in Excel) ===
        public decimal ExtraAdvanceAmount { get; set; }

        // === Calculated Balance (same as Excel formula) ===
        [Display(Name = "CALC BALANCE")]
        public decimal CalculatedBalance => NetCashAmount - ShortAmount
            - AdvanceAmounts.Sum(a => a.Amount)
            - ExtraAdvanceAmount;

        public int CashReportId { get; set; }
    }
}
