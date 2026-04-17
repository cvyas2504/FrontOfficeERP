using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Controllers
{
    public class MISController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public MISController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        public async Task<IActionResult> Index()
        {
            if (!await _authService.HasModuleAccessAsync("MIS", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);

            // CashReports for today
            var todayReport = await _context.CashReports
                .FirstOrDefaultAsync(r => r.ReportDate.Date == today.Date);

            decimal todayOpd = todayReport?.NetOpdCash ?? 0;
            decimal todayIpd = todayReport?.NetIpdCash ?? 0;
            decimal todayTotal = todayReport?.NetAmount ?? 0;

            // CashReports for this month
            var monthReports = await _context.CashReports
                .Where(r => r.ReportDate >= monthStart && r.ReportDate <= today)
                .ToListAsync();

            decimal monthTotal = 0, monthOpdCash = 0, monthIpdCash = 0;
            decimal monthCard = 0, monthOnline = 0, monthTpa = 0;
            decimal monthCash = 0, monthCheque = 0;
            decimal monthNeft = 0, monthTransferAC = 0, monthTransferHO = 0;
            int monthDays = monthReports.Count;

            foreach (var r in monthReports)
            {
                monthOpdCash += r.NetOpdCash;
                monthIpdCash += r.NetIpdCash;
                monthTpa += r.TpaAmount;
                monthCard += r.ByCardPaytm;
                monthOnline += r.OpPaytm + r.IpPaytm;
                monthCheque += r.Cheque;
                monthNeft += r.NeftImpsRtgs;
                monthTransferAC += r.TransferToAccount;
                monthTransferHO += r.TransferToHO;
                monthTotal += r.NetAmount;
                monthCash += r.TotalCash;
            }

            // Daily collection for chart (last 30 days)
            var dailyData = await _context.CashReports
                .Where(r => r.ReportDate >= today.AddDays(-30))
                .OrderBy(r => r.ReportDate)
                .Select(r => new {
                    EntryDate = r.ReportDate,
                    Total = r.NetAmount,
                    OpdCash = r.NetOpdCash,
                    IpdCash = r.NetIpdCash,
                    NetCash = r.NetCashAmount,
                    Balance = r.BalanceAmount
                })
                .ToListAsync();

            // Top staff from Counters this month
            var topStaffList = new List<dynamic>();
            if (monthReports.Count > 0)
            {
                var staffData = monthReports
                    .SelectMany(r => r.Counters ?? new List<CashReportCounter>())
                    .GroupBy(c => c.StaffName)
                    .Select(g => new { StaffName = g.Key, Total = g.Sum(c => c.Total) })
                    .OrderByDescending(x => x.Total)
                    .Take(10)
                    .ToList();
                foreach (var s in staffData)
                    topStaffList.Add(s);
            }

            // Payment mode breakdown for this month
            var paymentBreakdown = new
            {
                Cash = monthCash,
                ChequeDD = monthCheque,
                CardDC = monthCard,
                Paytm = monthOnline,
                NeftIMPS = monthNeft,
                TransferAC = monthTransferAC,
                TransferHO = monthTransferHO,
                TPA = monthTpa
            };

            ViewBag.TodayNetCash = todayReport?.NetCashAmount ?? 0;
            ViewBag.TodayBalance = todayReport?.BalanceAmount ?? 0;
            ViewBag.MonthNetCash = monthReports.Sum(r => r.NetCashAmount);
            ViewBag.MonthBalance = monthReports.Sum(r => r.BalanceAmount);

            ViewBag.TodayTotal = todayTotal;
            ViewBag.TodayOpd = todayOpd;
            ViewBag.TodayIpd = todayIpd;
            ViewBag.MonthTotal = monthTotal;
            ViewBag.MonthOpdCash = monthOpdCash;
            ViewBag.MonthIpdCash = monthIpdCash;
            ViewBag.MonthCard = monthCard;
            ViewBag.MonthOnline = monthOnline + monthNeft + monthTransferAC + monthTransferHO;
            ViewBag.MonthDays = monthDays;
            ViewBag.MonthTpa = monthTpa;
            ViewBag.DailyData = dailyData;
            ViewBag.TopStaff = topStaffList;
            ViewBag.PaymentBreakdown = paymentBreakdown;

            return View();
        }

        public async Task<IActionResult> CombinedReport(DateTime? startDate, DateTime? endDate)
        {
            if (!await _authService.HasModuleAccessAsync("MIS", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            var start = startDate ?? new DateTime(today.Year, today.Month, 1);
            var end = endDate ?? today;

            var reports = await _context.CashReports
                .Where(r => r.ReportDate >= start && r.ReportDate <= end)
                .OrderBy(r => r.ReportDate)
                .ToListAsync();

            // Get counter data separately
            var counterData = new Dictionary<int, List<CashReportCounter>>();
            foreach (var r in reports)
            {
                var counters = await _context.CashReportCounters
                    .Where(c => c.CashReportId == r.Id)
                    .ToListAsync();
                counterData[r.Id] = counters;
            }

            // Day-wise summary
            var daySummary = reports.Select(r =>
            {
                var counters = counterData.ContainsKey(r.Id) ? counterData[r.Id] : new List<CashReportCounter>();
                return new
                {
                    Date = r.ReportDate,
                    StaffCount = counters.Count,
                    NetOpdCash = r.NetOpdCash,
                    NetIpdCash = r.NetIpdCash,
                    TotalCash = r.TotalCash,
                    NetAmount = r.NetAmount,
                    NetCashAmount = r.NetCashAmount,
                    BalanceAmount = r.BalanceAmount,
                    OpdDiscount = r.OpDiscount,
                    OpdRefund = r.OpRefund,
                    IpdDiscount = r.IpDiscount,
                    IpdRefund = r.IpRefund,
                    TpaAmount = r.TpaAmount,
                    Card = r.ByCardPaytm,
                    Cheque = r.Cheque,
                    NeftIMPS = r.NeftImpsRtgs,
                    ImpsRefund = r.ImpsRefund,
                    TransferAC = r.TransferToAccount,
                    TransferHO = r.TransferToHO,
                    SectionBCard = r.SectionBCard,
                    SectionBCheque = r.SectionBCheque,
                    SectionBPaytm = r.SectionBPaytm,
                    SectionBTransferAC = r.SectionBTransferAccount,
                    SectionBTransferHO = r.SectionBTransferHO,
                    SectionBCash = r.SectionBCash,
                    DenominationTotal = counters.Sum(c => c.Total)
                };
            }).ToList();

            // Grand totals
            var grand = new
            {
                NetOpdCash = daySummary.Sum(d => d.NetOpdCash),
                NetIpdCash = daySummary.Sum(d => d.NetIpdCash),
                TotalCash = daySummary.Sum(d => d.TotalCash),
                NetAmount = daySummary.Sum(d => d.NetAmount),
                NetCashAmount = daySummary.Sum(d => d.NetCashAmount),
                BalanceAmount = daySummary.Sum(d => d.BalanceAmount),
                OpdDiscount = daySummary.Sum(d => d.OpdDiscount),
                OpdRefund = daySummary.Sum(d => d.OpdRefund),
                IpdDiscount = daySummary.Sum(d => d.IpdDiscount),
                IpdRefund = daySummary.Sum(d => d.IpdRefund),
                TpaAmount = daySummary.Sum(d => d.TpaAmount),
                Card = daySummary.Sum(d => d.Card),
                Cheque = daySummary.Sum(d => d.Cheque),
                NeftIMPS = daySummary.Sum(d => d.NeftIMPS),
                ImpsRefund = daySummary.Sum(d => d.ImpsRefund),
                TransferAC = daySummary.Sum(d => d.TransferAC),
                TransferHO = daySummary.Sum(d => d.TransferHO),
                SectionBCard = daySummary.Sum(d => d.SectionBCard),
                SectionBCheque = daySummary.Sum(d => d.SectionBCheque),
                SectionBPaytm = daySummary.Sum(d => d.SectionBPaytm),
                SectionBTransferAC = daySummary.Sum(d => d.SectionBTransferAC),
                SectionBTransferHO = daySummary.Sum(d => d.SectionBTransferHO),
                SectionBCash = daySummary.Sum(d => d.SectionBCash),
                DenominationTotal = daySummary.Sum(d => d.DenominationTotal)
            };

            // Staff-wise summary
            var staffSummary = counterData.Values
                .SelectMany(list => list)
                .GroupBy(c => c.StaffName)
                .Select(g => new
                {
                    StaffName = g.Key,
                    Days = g.Select(c => c.CashReportId).Distinct().Count(),
                    Total = g.Sum(c => c.Total)
                })
                .OrderByDescending(s => s.Total)
                .ToList();

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");
            ViewBag.DaySummary = daySummary;
            ViewBag.Grand = grand;
            ViewBag.StaffSummary = staffSummary;

            return View();
        }
    }
}
