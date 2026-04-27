using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class ReportController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public ReportController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        // ==================== REPORT INDEX ====================
        public async Task<IActionResult> Index()
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");
            return View();
        }

        // ==================== 1. DAILY CASH SUMMARY ====================
        public async Task<IActionResult> DailyCashSummary(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? today;
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var reports = await _context.CashReports
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var summary = reports.Select(r => new
            {
                Date = r.ReportDate,
                NetOPD = r.NetOpdCash,
                NetIPD = r.NetIpdCash,
                TotalCash = r.TotalCash,
                OPDiscount = r.OpDiscount,
                OPRefund = r.OpRefund,
                IPDiscount = r.IpDiscount,
                IPRefund = r.IpRefund,
                TPA = r.TpaAmount,
                NetAmount = r.NetAmount,
                Card = r.ByCardPaytm,
                Cheque = r.Cheque,
                Online = r.NeftImpsRtgs,
                IMPSRefund = r.ImpsRefund,
                TransferAC = r.TransferToAccount,
                TransferHO = r.TransferToHO,
                ShortAmount = r.ShortAmount
            }).ToList();

            var grand = new
            {
                NetOPD = summary.Sum(s => s.NetOPD),
                NetIPD = summary.Sum(s => s.NetIPD),
                TotalCash = summary.Sum(s => s.TotalCash),
                OPDiscount = summary.Sum(s => s.OPDiscount),
                OPRefund = summary.Sum(s => s.OPRefund),
                IPDiscount = summary.Sum(s => s.IPDiscount),
                IPRefund = summary.Sum(s => s.IPRefund),
                TPA = summary.Sum(s => s.TPA),
                NetAmount = summary.Sum(s => s.NetAmount),
                Card = summary.Sum(s => s.Card),
                Cheque = summary.Sum(s => s.Cheque),
                Online = summary.Sum(s => s.Online),
                IMPSRefund = summary.Sum(s => s.IMPSRefund),
                TransferAC = summary.Sum(s => s.TransferAC),
                TransferHO = summary.Sum(s => s.TransferHO),
                ShortAmount = summary.Sum(s => s.ShortAmount)
            };

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Daily Cash Summary Report";
            ViewBag.Summary = summary;
            ViewBag.Grand = grand;
            ViewBag.DaysCount = summary.Count;
            return View();
        }

        // ==================== 2. COMPANY OUTSTANDING ====================
        public async Task<IActionResult> CompanyOutstanding(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? new DateTime(today.Year, today.Month, 1);
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var reports = await _context.CashReports
                .Include(r => r.CompanyOutstandings)
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var companyData = reports
                .SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>())
                .GroupBy(co => co.CompanyName)
                .Select(g => new
                {
                    CompanyName = g.Key,
                    TotalOPOutstandingOPD = g.Sum(co => co.OpOsOpd),
                    TotalIPOutstandingIPD = g.Sum(co => co.IpOsIpd),
                    TotalIPOutstandingDIS = g.Sum(co => co.IpOsDis),
                    TotalIPOutstandingREC = g.Sum(co => co.IpOsRec),
                    TotalOPOutstandingREC = g.Sum(co => co.OpOsRec),
                    DaysReported = g.Select(co => co.CashReportId).Distinct().Count()
                }).OrderBy(c => c.CompanyName).ToList();

            var grand = new
            {
                TotalOPOutstandingOPD = companyData.Sum(c => c.TotalOPOutstandingOPD),
                TotalIPOutstandingIPD = companyData.Sum(c => c.TotalIPOutstandingIPD),
                TotalIPOutstandingDIS = companyData.Sum(c => c.TotalIPOutstandingDIS),
                TotalIPOutstandingREC = companyData.Sum(c => c.TotalIPOutstandingREC),
                TotalOPOutstandingREC = companyData.Sum(c => c.TotalOPOutstandingREC),
                DaysReported = companyData.Sum(c => c.DaysReported)
            };

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Company Outstanding Report";
            ViewBag.CompanyData = companyData;
            ViewBag.Grand = grand;
            return View();
        }

        // ==================== 3. STAFF DENOMINATION ====================
        public async Task<IActionResult> StaffDenomination(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? today;
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var reports = await _context.CashReports
                .Include(r => r.Counters)
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var staffData = reports
                .SelectMany(r => (r.Counters ?? new List<CashReportCounter>()).Select(c => new { ReportDate = r.ReportDate, Counter = c }))
                .GroupBy(x => x.Counter.StaffName)
                .Select(g => new
                {
                    StaffName = g.Key,
                    DaysWorked = g.Select(x => x.ReportDate).Distinct().Count(),
                    TotalCollection = g.Sum(x => x.Counter.Total),
                    AvgPerDay = g.Select(x => x.ReportDate).Distinct().Count() > 0
                        ? Math.Round(g.Sum(x => x.Counter.Total) / g.Select(x => x.ReportDate).Distinct().Count(), 2) : 0,
                    MaxSingleDay = g.Max(x => x.Counter.Total)
                }).OrderByDescending(s => s.TotalCollection).ToList();

            var dailyDetail = reports.Select(r => new
            {
                Date = r.ReportDate,
                Counters = (r.Counters ?? new List<CashReportCounter>()).Select(c => new
                {
                    StaffName = c.StaffName, Total = c.Total, CreatedBy = c.CreatedBy
                }).ToList()
            }).SelectMany(d => d.Counters.Select(c => new
            {
                Date = d.Date, StaffName = c.StaffName, Total = c.Total, CreatedBy = c.CreatedBy
            })).ToList();

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Staff Denomination Report";
            ViewBag.StaffData = staffData;
            ViewBag.DailyDetail = dailyDetail;
            return View();
        }

        // ==================== 4. CASH CENTER ====================
        public async Task<IActionResult> CashCenter(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? today;
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var entries = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .Where(e => e.EntryDate >= start && e.EntryDate <= end)
                .OrderBy(e => e.EntryDate).ToListAsync();

            var summary = entries.Select(e => new
            {
                Date = e.EntryDate,
                StaffCount = e.UserEntries?.Count ?? 0,
                TotalOPDCash = e.UserEntries?.Sum(ue => ue.OpdCash) ?? 0,
                TotalIPDCash = e.UserEntries?.Sum(ue => ue.IpdCash) ?? 0,
                TotalCash = e.UserEntries?.Sum(ue => ue.Cash) ?? 0,
                TotalCard = e.UserEntries?.Sum(ue => ue.CardDC) ?? 0,
                TotalCheque = e.UserEntries?.Sum(ue => ue.ChequeDD) ?? 0,
                TotalPaytm = e.UserEntries?.Sum(ue => ue.Paytm) ?? 0,
                TotalTransferAC = e.UserEntries?.Sum(ue => ue.TransferAC) ?? 0,
                TotalTransferHO = e.UserEntries?.Sum(ue => ue.TransferHO) ?? 0,
                GrandTotal = e.UserEntries?.Sum(ue => ue.Total) ?? 0
            }).ToList();

            var grand = new
            {
                StaffCount = entries.Sum(e => e.UserEntries?.Count ?? 0),
                TotalOPDCash = summary.Sum(s => s.TotalOPDCash),
                TotalIPDCash = summary.Sum(s => s.TotalIPDCash),
                TotalCash = summary.Sum(s => s.TotalCash),
                TotalCard = summary.Sum(s => s.TotalCard),
                TotalCheque = summary.Sum(s => s.TotalCheque),
                TotalPaytm = summary.Sum(s => s.TotalPaytm),
                TotalTransferAC = summary.Sum(s => s.TotalTransferAC),
                TotalTransferHO = summary.Sum(s => s.TotalTransferHO),
                GrandTotal = summary.Sum(s => s.GrandTotal)
            };

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Cash Center Report";
            ViewBag.Summary = summary;
            ViewBag.Grand = grand;
            return View();
        }

        // ==================== 5. COMPANY MASTER REPORT ====================
        public async Task<IActionResult> CompanyMasterReport()
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");
            var companies = await _context.CompanyMasters.OrderBy(c => c.CompanyName).ToListAsync();
            ViewBag.ReportTitle = "Company Master Report";
            ViewBag.Companies = companies;
            ViewBag.TotalCompanies = companies.Count;
            return View();
        }

        // ==================== 6. USER / EMPLOYEE REPORT ====================
        public async Task<IActionResult> UserEmployeeReport()
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");
            var users = await _context.Users
                .Include(u => u.Employee).ThenInclude(e => e!.DutyShift)
                .Include(u => u.ModuleAccesses)
                .OrderBy(u => u.Username).ToListAsync();

            var reportData = users.Select(u => new
            {
                Id = u.Id, Username = u.Username, Email = u.Email,
                IsActive = u.IsActive, IsAdmin = u.IsAdmin,
                EmployeeName = u.Employee?.FullName, EmployeeCode = u.Employee?.EmployeeCode,
                Department = u.Employee?.Department, Designation = u.Employee?.Designation,
                Phone = u.Employee?.Phone, Shift = u.Employee?.DutyShift?.DisplayText,
                ModuleCount = u.ModuleAccesses?.Count ?? 0,
                ModuleNames = u.ModuleAccesses?.Where(ma => ma.CanView).Select(ma => ma.ModuleName).ToList() ?? new List<string>(),
                CreatedAt = u.CreatedAt, LastLogin = u.LastLogin
            }).ToList();

            ViewBag.ReportTitle = "User & Employee Report";
            ViewBag.ReportData = reportData;
            ViewBag.TotalUsers = reportData.Count;
            ViewBag.ActiveUsers = reportData.Count(u => u.IsActive);
            ViewBag.AdminUsers = reportData.Count(u => u.IsAdmin);
            return View();
        }

        // ==================== 7. MONTHLY COLLECTION ====================
        public async Task<IActionResult> MonthlyCollection(int? year, int? month)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var selectedYear = year ?? today.Year;
            var selectedMonth = month ?? today.Month;
            var start = new DateTime(selectedYear, selectedMonth, 1);
            var end = start.AddMonths(1).AddDays(-1);

            var reports = await _context.CashReports
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var weeklyData = reports.GroupBy(r => ((int)(r.ReportDate.Day - 1) / 7) + 1)
                .Select(g => new
                {
                    Week = g.Key, Days = g.Count(),
                    NetOPD = g.Sum(r => r.NetOpdCash), NetIPD = g.Sum(r => r.NetIpdCash),
                    TotalCash = g.Sum(r => r.TotalCash), TPA = g.Sum(r => r.TpaAmount),
                    NetAmount = g.Sum(r => r.NetAmount), Card = g.Sum(r => r.ByCardPaytm),
                    Cheque = g.Sum(r => r.Cheque), Online = g.Sum(r => r.NeftImpsRtgs),
                    AvgPerDay = g.Count() > 0 ? Math.Round(g.Sum(r => r.NetAmount) / g.Count(), 2) : 0
                }).OrderBy(w => w.Week).ToList();

            var paymentModes = new
            {
                CashAmount = reports.Sum(r => r.TotalCash), CardAmount = reports.Sum(r => r.ByCardPaytm),
                ChequeAmount = reports.Sum(r => r.Cheque), PaytmAmount = reports.Sum(r => r.OpPaytm + r.IpPaytm),
                NeftAmount = reports.Sum(r => r.NeftImpsRtgs), TransferACAmount = reports.Sum(r => r.TransferToAccount),
                TransferHOAmount = reports.Sum(r => r.TransferToHO), TpaAmount = reports.Sum(r => r.TpaAmount),
                ImpsRefundAmount = reports.Sum(r => r.ImpsRefund), ShortAmount = reports.Sum(r => r.ShortAmount)
            };

            ViewBag.Year = selectedYear; ViewBag.Month = selectedMonth;
            ViewBag.MonthName = new DateTime(selectedYear, selectedMonth, 1).ToString("MMMM yyyy");
            ViewBag.ReportTitle = $"Monthly Collection Summary - {ViewBag.MonthName}";
            ViewBag.WeeklyData = weeklyData; ViewBag.PaymentModes = paymentModes;
            ViewBag.DailyReports = reports;
            ViewBag.DaysInMonth = DateTime.DaysInMonth(selectedYear, selectedMonth);
            ViewBag.ReportingDays = reports.Count;
            return View();
        }

        // ==================== 8. SECTION E DETAILED ====================
        public async Task<IActionResult> SectionEDetailed(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? new DateTime(today.Year, today.Month, 1);
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var reports = await _context.CashReports
                .Include(r => r.CompanyOutstandings)
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var allCompanies = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>())
                .Select(co => co.CompanyName).Distinct().OrderBy(n => n).ToList();

            var matrix = allCompanies.Select(company => new
            {
                CompanyName = company,
                DailyData = reports.Select(r =>
                {
                    var co = (r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).FirstOrDefault(c => c.CompanyName == company);
                    return new
                    {
                        Date = r.ReportDate,
                        OPOutstandingOPD = co?.OpOsOpd ?? 0, IPOutstandingIPD = co?.IpOsIpd ?? 0,
                        IPOutstandingDis = co?.IpOsDis ?? 0, IPOutstandingRec = co?.IpOsRec ?? 0,
                        OPOutstandingRec = co?.OpOsRec ?? 0
                    };
                }).ToList(),
                TotalOPOutstandingOPD = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).Where(co => co.CompanyName == company).Sum(co => co.OpOsOpd),
                TotalIPOutstandingIPD = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).Where(co => co.CompanyName == company).Sum(co => co.IpOsIpd),
                TotalIPOutstandingDis = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).Where(co => co.CompanyName == company).Sum(co => co.IpOsDis),
                TotalIPOutstandingRec = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).Where(co => co.CompanyName == company).Sum(co => co.IpOsRec),
                TotalOPOutstandingRec = reports.SelectMany(r => r.CompanyOutstandings ?? new List<CashReportCompanyOutstanding>()).Where(co => co.CompanyName == company).Sum(co => co.OpOsRec)
            }).ToList();

            var grandTotal = new
            {
                TotalOPOutstandingOPD = matrix.Sum(m => m.TotalOPOutstandingOPD),
                TotalIPOutstandingIPD = matrix.Sum(m => m.TotalIPOutstandingIPD),
                TotalIPOutstandingDis = matrix.Sum(m => m.TotalIPOutstandingDis),
                TotalIPOutstandingRec = matrix.Sum(m => m.TotalIPOutstandingRec),
                TotalOPOutstandingRec = matrix.Sum(m => m.TotalOPOutstandingRec)
            };

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Section E - Company Outstanding Detailed Report";
            ViewBag.Matrix = matrix;
            ViewBag.Dates = reports.Select(r => r.ReportDate).ToList();
            ViewBag.CompanyCount = allCompanies.Count;
            ViewBag.GrandTotal = grandTotal;
            return View();
        }

        // ==================== 9. TRANSACTION DETAIL ====================
        public async Task<IActionResult> TransactionDetail(DateTime? date)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");
            var selectedDate = date ?? DateTime.Today;
            var report = await _context.CashReports
                .Include(r => r.Transactions!.OrderBy(t => t.RowOrder))
                .Include(r => r.CompanyOutstandings)
                .Include(r => r.StaffCollections)
                .Include(r => r.Counters)
                .FirstOrDefaultAsync(r => r.ReportDate.Date == selectedDate.Date);

            ViewBag.Date = selectedDate.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = $"Transaction Detail Report - {selectedDate:dd-MMM-yyyy}";
            ViewBag.Report = report;
            return View();
        }

        // ==================== 10. PAYMENT MODE ANALYSIS ====================
        public async Task<IActionResult> PaymentModeAnalysis(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("Report", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? new DateTime(today.Year, today.Month, 1);
            var end = endDate ?? today;
            if (start > end) { var tmp = start; start = end; end = tmp; }

            var reports = await _context.CashReports
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate).ToListAsync();

            var dailyPayments = reports.Select(r => new
            {
                Date = r.ReportDate, Cash = r.TotalCash, Card = r.SectionBCard,
                Cheque = r.SectionBCheque, Paytm = r.SectionBPaytm,
                TransferAC = r.SectionBTransferAccount, TransferHO = r.SectionBTransferHO,
                NEFT = r.NeftImpsRtgs, TPA = r.TpaAmount, Total = r.NetAmount
            }).ToList();

            var totalPeriod = new
            {
                Cash = dailyPayments.Sum(d => d.Cash), Card = dailyPayments.Sum(d => d.Card),
                Cheque = dailyPayments.Sum(d => d.Cheque), Paytm = dailyPayments.Sum(d => d.Paytm),
                TransferAC = dailyPayments.Sum(d => d.TransferAC), TransferHO = dailyPayments.Sum(d => d.TransferHO),
                NEFT = dailyPayments.Sum(d => d.NEFT), TPA = dailyPayments.Sum(d => d.TPA),
                Total = dailyPayments.Sum(d => d.Total)
            };

            var grandTotal = totalPeriod.Total > 0 ? totalPeriod.Total : 1;

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.ReportTitle = "Payment Mode Analysis Report";
            ViewBag.DailyPayments = dailyPayments;
            ViewBag.TotalPeriod = totalPeriod;
            ViewBag.PercentageCash = Math.Round(totalPeriod.Cash / grandTotal * 100, 1);
            ViewBag.PercentageCard = Math.Round(totalPeriod.Card / grandTotal * 100, 1);
            ViewBag.PercentageCheque = Math.Round(totalPeriod.Cheque / grandTotal * 100, 1);
            ViewBag.PercentageOnline = Math.Round((totalPeriod.Paytm + totalPeriod.NEFT + totalPeriod.TransferAC + totalPeriod.TransferHO) / grandTotal * 100, 1);
            ViewBag.PercentageTPA = Math.Round(totalPeriod.TPA / grandTotal * 100, 1);
            return View();
        }
    }
}
