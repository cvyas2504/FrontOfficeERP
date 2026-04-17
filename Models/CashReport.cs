using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CashReport
    {
        [Key]
        public int Id { get; set; }

        [Required, Display(Name = "Report Date")]
        public DateTime ReportDate { get; set; }

        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Section A - OP Summary (mapped from Section B)
        [Display(Name = "NET OPD Cash")]
        public decimal NetOpdCash { get; set; }

        [Display(Name = "OP Discount")]
        public decimal OpDiscount { get; set; }

        [Display(Name = "OP Refund")]
        public decimal OpRefund { get; set; }

        [Display(Name = "OP Outstand")]
        public decimal OpOutstand { get; set; }

        [Display(Name = "OP Outstand Dis.")]
        public decimal OpOutstandDis { get; set; }

        [Display(Name = "OP Outstand Rec.")]
        public decimal OpOutstandRec { get; set; }

        // OPD Collection (formula: NetOpdCash + OpDiscount + OpRefund + OpOutstand)
        [Display(Name = "OPD Collection")]
        public decimal OpCash { get; set; }

        // Section A - IP Summary (mapped from Section B)
        [Display(Name = "NET IPD Cash")]
        public decimal NetIpdCash { get; set; }

        [Display(Name = "IP Discount")]
        public decimal IpDiscount { get; set; }

        [Display(Name = "IP Refund")]
        public decimal IpRefund { get; set; }

        [Display(Name = "IP Outstand")]
        public decimal IpOutstand { get; set; }

        [Display(Name = "IP Outstand Dis.")]
        public decimal IpOutstandDis { get; set; }

        [Display(Name = "IP Outstand Rec.")]
        public decimal IpOutstandRec { get; set; }

        // IPD Collection (formula: NetIpdCash + IpDiscount + IpRefund + IpOutstand)
        [Display(Name = "IPD Collection")]
        public decimal IpCash { get; set; }

        // Section F - Additional Fields
        [Display(Name = "TPA Amount")]
        public decimal TpaAmount { get; set; }

        [Display(Name = "BY CARD/PAYTM")]
        public decimal ByCardPaytm { get; set; }

        [Display(Name = "NEFT/IMPS/RTGS")]
        public decimal NeftImpsRtgs { get; set; }

        [Display(Name = "Cheque")]
        public decimal Cheque { get; set; }

        [Display(Name = "IMPS Refund")]
        public decimal ImpsRefund { get; set; }

        [Display(Name = "Transfer To A/C")]
        public decimal TransferToAccount { get; set; }

        [Display(Name = "Transfer To HO")]
        public decimal TransferToHO { get; set; }

        [Display(Name = "Short Amount")]
        public decimal ShortAmount { get; set; }

        [Display(Name = "Short Amount User")]
        public string? ShortAmountUser { get; set; }

        [Display(Name = "Advance Amount 1")]
        public decimal AdvanceAmount1 { get; set; }

        [Display(Name = "Advance Date 1")]
        public DateTime? AdvanceDate1 { get; set; }

        [Display(Name = "Advance Amount 2")]
        public decimal AdvanceAmount2 { get; set; }

        [Display(Name = "Advance Date 2")]
        public DateTime? AdvanceDate2 { get; set; }

        // IMPS Summary
        [Display(Name = "IMPS Amount")]
        public decimal ImpsAmount { get; set; }

        // Calculated Summary Fields (calculated on frontend, saved to DB)
        [Display(Name = "Total Cash (OPD+IPD)")]
        public decimal TotalCash { get; set; }

        [Display(Name = "Net Amount (OPD+IPD+TPA)")]
        public decimal NetAmount { get; set; }

        [Display(Name = "Net Cash Amount")]
        public decimal NetCashAmount { get; set; }

        [Display(Name = "Balance Amount")]
        public decimal BalanceAmount { get; set; }

        [Display(Name = "OP PAYTM")]
        public decimal OpPaytm { get; set; }

        [Display(Name = "IP PAYTM")]
        public decimal IpPaytm { get; set; }

        [Display(Name = "Section B Total Card")]
        public decimal SectionBCard { get; set; }

        [Display(Name = "Section B Total Cheque")]
        public decimal SectionBCheque { get; set; }

        [Display(Name = "Section B Total Paytm")]
        public decimal SectionBPaytm { get; set; }

        [Display(Name = "Section B Total TransferAC")]
        public decimal SectionBTransferAccount { get; set; }

        [Display(Name = "Section B Total TransferHO")]
        public decimal SectionBTransferHO { get; set; }

        [Display(Name = "Section B Total Cash")]
        public decimal SectionBCash { get; set; }

        // Navigation properties
        public ICollection<CashReportTransaction>? Transactions { get; set; }
        public ICollection<CashReportCounter>? Counters { get; set; }
        public ICollection<CashReportCompanyOutstanding>? CompanyOutstandings { get; set; }
        public ICollection<CashReportStaffCollection>? StaffCollections { get; set; }
    }

    public class CashReportTransaction
    {
        [Key]
        public int Id { get; set; }

        public int CashReportId { get; set; }

        public int RowOrder { get; set; }

        public decimal Opd { get; set; }
        public decimal Ip { get; set; }
        public decimal DueIp { get; set; }
        public decimal DueOp { get; set; }
        public decimal DisOp { get; set; }
        public decimal DisIp { get; set; }
        public decimal Cancel { get; set; }
        public decimal Refund { get; set; }
        public decimal Card { get; set; }
        public decimal Cheque { get; set; }
        public decimal Paytm { get; set; }
        public decimal TransferAccount { get; set; }
        public decimal TransferHO { get; set; }
        public decimal Cash { get; set; }

        public CashReport? CashReport { get; set; }
    }

    public class CashReportCounter
    {
        [Key]
        public int Id { get; set; }

        public int CashReportId { get; set; }

        [MaxLength(100)]
        public string StaffName { get; set; } = string.Empty;

        public int Denom2000 { get; set; }
        public int Denom500 { get; set; }
        public int Denom200 { get; set; }
        public int Denom100 { get; set; }
        public int Denom50 { get; set; }
        public int Denom20 { get; set; }
        public int Denom10 { get; set; }
        public int Denom5 { get; set; }
        public int Denom1 { get; set; }

        [Display(Name = "Total")]
        public decimal Total { get; set; }

        public string? CreatedBy { get; set; }

        public CashReport? CashReport { get; set; }
    }

    public class CashReportCompanyOutstanding
    {
        [Key]
        public int Id { get; set; }

        public int CashReportId { get; set; }

        [MaxLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        [Display(Name = "OP O/S OPD")]
        public decimal OpOsOpd { get; set; }

        [Display(Name = "IP O/S IPD")]
        public decimal IpOsIpd { get; set; }

        [Display(Name = "IP O/S DIS.")]
        public decimal IpOsDis { get; set; }

        [Display(Name = "IP O/S REC.")]
        public decimal IpOsRec { get; set; }

        [Display(Name = "OP O/S REC.")]
        public decimal OpOsRec { get; set; }

        public CashReport? CashReport { get; set; }
    }

    public class CashReportStaffCollection
    {
        [Key]
        public int Id { get; set; }

        public int CashReportId { get; set; }

        [MaxLength(100)]
        public string StaffName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string CollectedFrom { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        public CashReport? CashReport { get; set; }
    }
}
