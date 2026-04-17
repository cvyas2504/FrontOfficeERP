using System.ComponentModel.DataAnnotations;

namespace FrontOfficeERP.Models
{
    public class CompanyOutstanding
    {
        public int Id { get; set; }

        [Display(Name = "S.No")]
        public int SerialNo { get; set; }

        [Display(Name = "Company Name")]
        [StringLength(100)]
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

        public int CashReportId { get; set; }
    }
}
