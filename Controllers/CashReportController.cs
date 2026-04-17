using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FrontOfficeERP.Controllers
{
    public class CashReportController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        private static string ColLetter(int col)
        {
            string s = "";
            while (col > 0) { col--; s = (char)('A' + col % 26) + s; col /= 26; }
            return s;
        }

        public CashReportController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        // ==================== INDEX ====================
        public async Task<IActionResult> Index()
        {
            if (!await _authService.HasModuleAccessAsync("CashReport", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var reports = await _context.CashReports
                .OrderByDescending(r => r.ReportDate)
                .ToListAsync();

            ViewBag.CanCreate = await _authService.HasModuleAccessAsync("CashReport", "Create");
            ViewBag.CanEdit = await _authService.HasModuleAccessAsync("CashReport", "Edit");
            ViewBag.CanDelete = await _authService.HasModuleAccessAsync("CashReport", "Delete");
            ViewBag.CanPrint = await _authService.HasModuleAccessAsync("CashReport", "Print");
            ViewBag.IsAdmin = _authService.IsAdmin();

            return View(reports);
        }

        // ==================== CREATE OR EDIT ====================
        public async Task<IActionResult> Entry(int? id, DateTime? date)
        {
            if (!await _authService.HasModuleAccessAsync("CashReport", "Edit"))
                return RedirectToAction("AccessDenied", "Account");

            CashReport report;
            var reportDate2 = date ?? DateTime.Today;

            var cashCenterEntry = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .FirstOrDefaultAsync(e => e.EntryDate.Date == reportDate2.Date);
            ViewBag.CashCenterUserEntries = cashCenterEntry?.UserEntries?.ToList() ?? new List<CashCenterUserEntry>();

            // Load company list for Section E dropdown
            ViewBag.CompanyList = await _context.CompanyMasters
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.CompanyName)
                .Select(c => c.CompanyName)
                .ToListAsync();

            if (id.HasValue)
            {
                report = await _context.CashReports
                    .Include(r => r.Transactions!.OrderBy(t => t.RowOrder))
                    .Include(r => r.CompanyOutstandings!.OrderBy(co => co.CompanyName))
                    .Include(r => r.StaffCollections!.OrderBy(sc => sc.Id))
                    .FirstOrDefaultAsync(r => r.Id == id.Value);
                if (report == null) return NotFound();
            }
            else
            {
                report = await _context.CashReports
                    .Include(r => r.Transactions!.OrderBy(t => t.RowOrder))
                    .Include(r => r.CompanyOutstandings!.OrderBy(co => co.CompanyName))
                    .Include(r => r.StaffCollections!.OrderBy(sc => sc.Id))
                    .FirstOrDefaultAsync(r => r.ReportDate.Date == reportDate2.Date);

                if (report == null)
                {
                    report = new CashReport
                    {
                        ReportDate = reportDate2,
                        CreatedAt = DateTime.Now,
                        CreatedBy = _authService.GetCurrentUserId(),
                        Transactions = CreateDefaultTransactions(),
                        CompanyOutstandings = await CreateDefaultCompanyOutstandings(),
                        StaffCollections = new List<CashReportStaffCollection>()
                    };
                }
            }

            return View(report);
        }

        // ==================== SAVE REPORT ====================
        [HttpPost]
        public async Task<IActionResult> SaveReport(
            int? id,
            DateTime reportDate,
            decimal opCash, decimal opDiscount, decimal opRefund, decimal opOutstand,
            decimal opOutstandDis, decimal opOutstandRec,
            decimal ipCash, decimal ipDiscount, decimal ipRefund, decimal ipOutstand,
            decimal ipOutstandDis, decimal ipOutstandRec,
            decimal tpaAmount, decimal byCardPaytm, decimal neftImpsRtgs,
            decimal cheque, decimal impsRefund,
            decimal transferToAccount, decimal transferToHO,
            decimal shortAmount, string? shortAmountUser,
            decimal advanceAmount1, DateTime? advanceDate1,
            decimal advanceAmount2, DateTime? advanceDate2,
            decimal impsAmount, decimal opPaytm, decimal ipPaytm,
            string? transactionsJson,
            string? companyOutstandingsJson,
            string? staffCollectionsJson)
        {
            if (!await _authService.HasModuleAccessAsync("CashReport", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            CashReport report;

            if (id.HasValue && id.Value > 0)
            {
                report = await _context.CashReports
                    .Include(r => r.Transactions)
                    .Include(r => r.Counters)
                    .Include(r => r.CompanyOutstandings)
                    .Include(r => r.StaffCollections)
                    .FirstOrDefaultAsync(r => r.Id == id.Value);

                if (report == null) return Json(new { success = false, message = "Report not found." });

                _context.CashReportTransactions.RemoveRange(report.Transactions!);
                if (report.Counters != null)
                    _context.CashReportCounters.RemoveRange(report.Counters);
                _context.CashReportCompanyOutstandings.RemoveRange(report.CompanyOutstandings!);
                _context.CashReportStaffCollections.RemoveRange(report.StaffCollections!);
            }
            else
            {
                report = new CashReport
                {
                    CreatedAt = DateTime.Now,
                    CreatedBy = _authService.GetCurrentUserId()
                };
                _context.CashReports.Add(report);
            }

            report.ReportDate = reportDate;
            report.OpCash = opCash;
            report.OpDiscount = opDiscount;
            report.OpRefund = opRefund;
            report.OpOutstand = opOutstand;
            report.OpOutstandDis = opOutstandDis;
            report.OpOutstandRec = opOutstandRec;
            report.IpCash = ipCash;
            report.IpDiscount = ipDiscount;
            report.IpRefund = ipRefund;
            report.IpOutstand = ipOutstand;
            report.IpOutstandDis = ipOutstandDis;
            report.IpOutstandRec = ipOutstandRec;
            report.TpaAmount = tpaAmount;
            report.ByCardPaytm = byCardPaytm;
            report.NeftImpsRtgs = neftImpsRtgs;
            report.Cheque = cheque;
            report.ImpsRefund = impsRefund;
            report.TransferToAccount = transferToAccount;
            report.TransferToHO = transferToHO;
            report.ShortAmount = shortAmount;
            report.ShortAmountUser = shortAmountUser;
            report.AdvanceAmount1 = advanceAmount1;
            report.AdvanceDate1 = advanceDate1;
            report.AdvanceAmount2 = advanceAmount2;
            report.AdvanceDate2 = advanceDate2;
            report.ImpsAmount = impsAmount;
            report.OpPaytm = opPaytm;
            report.IpPaytm = ipPaytm;

            if (!string.IsNullOrEmpty(transactionsJson))
            {
                var transactions = JsonSerializer.Deserialize<List<TransactionDto>>(transactionsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (transactions != null)
                {
                    report.Transactions = transactions.Select(t => new CashReportTransaction
                    {
                        RowOrder = t.RowOrder,
                        Opd = t.Opd,
                        Ip = t.Ip,
                        DueIp = t.DueIp,
                        DueOp = t.DueOp,
                        DisOp = t.DisOp,
                        DisIp = t.DisIp,
                        Cancel = t.Cancel,
                        Refund = t.Refund,
                        Card = t.Card,
                        Cheque = t.Cheque,
                        Paytm = t.Paytm,
                        TransferAccount = t.TransferAccount,
                        TransferHO = t.TransferHO,
                        Cash = t.Cash
                    }).ToList();
                }
            }

            var ccEntry = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .FirstOrDefaultAsync(e => e.EntryDate.Date == report.ReportDate.Date);
            if (ccEntry?.UserEntries != null && ccEntry.UserEntries.Count > 0)
            {
                report.Counters = ccEntry.UserEntries.Select(ue => new CashReportCounter
                {
                    StaffName = ue.StaffName,
                    Denom2000 = ue.Denom2000,
                    Denom500 = ue.Denom500,
                    Denom200 = ue.Denom200,
                    Denom100 = ue.Denom100,
                    Denom50 = ue.Denom50,
                    Denom20 = ue.Denom20,
                    Denom10 = ue.Denom10,
                    Denom5 = ue.Denom5,
                    Denom1 = ue.Denom1,
                    Total = ue.Denom2000 * 2000 + ue.Denom500 * 500 + ue.Denom200 * 200 + ue.Denom100 * 100
                        + ue.Denom50 * 50 + ue.Denom20 * 20 + ue.Denom10 * 10 + ue.Denom5 * 5 + ue.Denom1
                }).ToList();
            }

            if (!string.IsNullOrEmpty(companyOutstandingsJson))
            {
                var companies = JsonSerializer.Deserialize<List<CompanyOutstandingDto>>(companyOutstandingsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (companies != null)
                {
                    report.CompanyOutstandings = companies.Select(co => new CashReportCompanyOutstanding
                    {
                        CompanyName = co.CompanyName,
                        OpOsOpd = co.OpOsOpd,
                        IpOsIpd = co.IpOsIpd,
                        IpOsDis = co.IpOsDis,
                        IpOsRec = co.IpOsRec,
                        OpOsRec = co.OpOsRec
                    }).ToList();
                }
            }

            if (!string.IsNullOrEmpty(staffCollectionsJson))
            {
                var collections = JsonSerializer.Deserialize<List<StaffCollectionDto>>(staffCollectionsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (collections != null)
                {
                    report.StaffCollections = collections.Select(sc => new CashReportStaffCollection
                    {
                        StaffName = sc.StaffName,
                        CollectedFrom = sc.CollectedFrom,
                        Amount = sc.Amount
                    }).ToList();
                }
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, id = report.Id, message = "Report saved successfully!" });
        }

        // ==================== DELETE REPORT ====================
        [HttpPost]
        public async Task<IActionResult> DeleteReport(int id)
        {
            if (!await _authService.HasModuleAccessAsync("CashReport", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            var report = await _context.CashReports
                .Include(r => r.Transactions)
                .Include(r => r.Counters)
                .Include(r => r.CompanyOutstandings)
                .Include(r => r.StaffCollections)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report != null)
            {
                _context.CashReports.Remove(report);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Report deleted successfully!" });
            }
            return Json(new { success = false, message = "Report not found!" });
        }
        // ==================== COMPANY MASTER ====================
        public async Task<IActionResult> CompanyMaster()
        {
            var list = await _context.CompanyMasters
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.CompanyName)
                .ToListAsync();
            return View(list);
        }

        [HttpPost]
        public async Task<IActionResult> CompanyMasterCreate(string CompanyName)
        {
            if (string.IsNullOrWhiteSpace(CompanyName))
            {
                TempData["ErrorMsg"] = "Company name is required.";
                return RedirectToAction("CompanyMaster");
            }

            var exists = await _context.CompanyMasters
                .AnyAsync(c => c.CompanyName.Trim().ToUpper() == CompanyName.Trim().ToUpper());
            if (exists)
            {
                TempData["ErrorMsg"] = "Company already exists.";
                return RedirectToAction("CompanyMaster");
            }

            var maxSort = await _context.CompanyMasters.MaxAsync(c => (int?)c.SortOrder) ?? 0;
            _context.CompanyMasters.Add(new CompanyMaster
            {
                CompanyName = CompanyName.Trim(),
                IsActive = true,
                SortOrder = maxSort + 1,
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
            TempData["SuccessMsg"] = "Company added successfully.";
            return RedirectToAction("CompanyMaster");
        }

        [HttpPost]
        public async Task<IActionResult> CompanyMasterDelete(int id)
        {
            var company = await _context.CompanyMasters.FindAsync(id);
            if (company != null)
            {
                _context.CompanyMasters.Remove(company);
                await _context.SaveChangesAsync();
                TempData["SuccessMsg"] = "Company deleted successfully.";
            }
            else
            {
                TempData["ErrorMsg"] = "Company not found.";
            }
            return RedirectToAction("CompanyMaster");
        }

        // ==================== DAILY CASH REPORT (View by Date) ====================
        public async Task<IActionResult> DailyCashReport(DateTime? date)
        {
            // Get current user name from session (set during login)
            ViewBag.CurrentUserName = HttpContext.Session.GetString("EmployeeName")
                ?? HttpContext.Session.GetString("Username")
                ?? "";

            if (!date.HasValue)
            {
                // No date selected — show date picker
                ViewBag.DateSelected = false;
                return View(null);
            }

            var reportDate = date.Value.Date;

            var report = await _context.CashReports
                .Include(r => r.CompanyOutstandings!.OrderBy(co => co.CompanyName))
                .FirstOrDefaultAsync(r => r.ReportDate.Date == reportDate);

            if (report == null)
            {
                ViewBag.DateSelected = true;
                ViewBag.ReportDate = reportDate;
                return View(null);
            }

            ViewBag.DateSelected = true;
            ViewBag.ReportDate = reportDate;
            return View(report);
        }

        // ==================== PRINT REPORT =====================
        public async Task<IActionResult> PrintReport(int id)
        {
            if (!await _authService.HasModuleAccessAsync("CashReport", "Print"))
                return RedirectToAction("AccessDenied", "Account");

            var report = await _context.CashReports
                .Include(r => r.Transactions!.OrderBy(t => t.RowOrder))
                .Include(r => r.Counters!.OrderBy(c => c.StaffName))
                .Include(r => r.CompanyOutstandings!.OrderBy(co => co.CompanyName))
                .Include(r => r.StaffCollections!.OrderBy(sc => sc.Id))
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null) return NotFound("Report not found.");

            if (report.Counters == null || report.Counters.Count == 0)
            {
                var ccEntry = await _context.CashCenterEntries
                    .Include(e => e.UserEntries)
                    .FirstOrDefaultAsync(e => e.EntryDate.Date == report.ReportDate.Date);
                if (ccEntry?.UserEntries != null)
                {
                    report.Counters = ccEntry.UserEntries.Select(ue => new CashReportCounter
                    {
                        StaffName = ue.StaffName,
                        Denom2000 = ue.Denom2000,
                        Denom500 = ue.Denom500,
                        Denom200 = ue.Denom200,
                        Denom100 = ue.Denom100,
                        Denom50 = ue.Denom50,
                        Denom20 = ue.Denom20,
                        Denom10 = ue.Denom10,
                        Denom5 = ue.Denom5,
                        Denom1 = ue.Denom1,
                        Total = ue.Denom2000 * 2000 + ue.Denom500 * 500 + ue.Denom200 * 200 + ue.Denom100 * 100
                            + ue.Denom50 * 50 + ue.Denom20 * 20 + ue.Denom10 * 10 + ue.Denom5 * 5 + ue.Denom1
                    }).ToList();
                }
            }

            return View(report);
        }

        // ==================== GET COMPANY LIST (JSON for Section E dropdown) ====================
        public async Task<IActionResult> GetCompanyList()
        {
            var list = await _context.CompanyMasters
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.CompanyName)
                .Select(c => c.CompanyName)
                .ToListAsync();
            return Json(list);
        }

        // ==================== HELPER METHODS ====================
        private static List<CashReportTransaction> CreateDefaultTransactions()
        {
            var list = new List<CashReportTransaction>();
            for (int i = 1; i <= 14; i++)
            {
                list.Add(new CashReportTransaction { RowOrder = i });
            }
            return list;
        }

        private async Task<List<CashReportCompanyOutstanding>> CreateDefaultCompanyOutstandings()
        {
            var names = await _context.CompanyMasters
                .Where(c => c.IsActive)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.CompanyName)
                .Select(c => c.CompanyName)
                .ToListAsync();

            if (names.Count == 0)
            {
                // Fallback if no companies in master table
                names = new List<string> {
                    "STAR HEALTH", "MEDI ASSIST", "PARAMOUNT HEALTH INS.", "HERITAGE HEALTH",
                    "RGHS", "GENINS INDIA", "VIDAL HEALTH", "ICICI LOMBARD",
                    "FAMILY HEALTH", "HZL", "ATDC-UDAIPUR"
                };
            }

            return names.Select(name => new CashReportCompanyOutstanding { CompanyName = name }).ToList();
        }
    }

    // DTOs for JSON deserialization
    public class TransactionDto
    {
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
    }

    public class CounterDto
    {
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
    }

    public class CompanyOutstandingDto
    {
        public string CompanyName { get; set; } = string.Empty;
        public decimal OpOsOpd { get; set; }
        public decimal IpOsIpd { get; set; }
        public decimal IpOsDis { get; set; }
        public decimal IpOsRec { get; set; }
        public decimal OpOsRec { get; set; }
    }

    public class StaffCollectionDto
    {
        public string StaffName { get; set; } = string.Empty;
        public string CollectedFrom { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}
