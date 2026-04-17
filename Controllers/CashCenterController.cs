using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace FrontOfficeERP.Controllers
{
    public class CashCenterController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public CashCenterController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        public async Task<IActionResult> Index(DateTime? date)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var selectedDate = date ?? DateTime.Today;
            var entry = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .FirstOrDefaultAsync(e => e.EntryDate.Date == selectedDate.Date);

            var recentEntries = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .OrderByDescending(e => e.EntryDate)
                .Take(10)
                .ToListAsync();

            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd");
            ViewBag.Entry = entry;
            ViewBag.RecentEntries = recentEntries;
            ViewBag.LoginUserName = HttpContext.Session.GetString("EmployeeName") ?? HttpContext.Session.GetString("Username") ?? "";
            ViewBag.LoginIsAdmin = (HttpContext.Session.GetInt32("IsAdmin") ?? 0) == 1;

            // Module-level permissions for view buttons
            ViewBag.CanCreate = await _authService.HasModuleAccessAsync("CashCenter", "Create");
            ViewBag.CanEdit = await _authService.HasModuleAccessAsync("CashCenter", "Edit");
            ViewBag.CanDelete = await _authService.HasModuleAccessAsync("CashCenter", "Delete");

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateEntry(string entryDate, string? remarks)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "Create"))
                return Json(new { success = false, message = "Access denied." });

            if (string.IsNullOrEmpty(entryDate) ||
                !DateTime.TryParseExact(entryDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDate))
            {
                return Json(new { success = false, message = "Invalid date format." });
            }

            var exists = await _context.CashCenterEntries.AnyAsync(e => e.EntryDate.Date == parsedDate.Date);
            if (exists)
            {
                return Json(new { success = false, message = "An entry for this date already exists." });
            }

            var entry = new CashCenterEntry
            {
                EntryDate = parsedDate,
                CreatedBy = _authService.GetCurrentUserId(),
                CreatedAt = DateTime.Now,
                Remarks = remarks
            };
            _context.CashCenterEntries.Add(entry);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Entry created successfully!", entryId = entry.Id });
        }

        [HttpPost]
        public async Task<IActionResult> AddStaffEntry([FromBody] CashCenterUserEntry userEntry)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "Create"))
                return Json(new { success = false, message = "Access denied." });

            if (userEntry == null || string.IsNullOrWhiteSpace(userEntry.StaffName))
                return Json(new { success = false, message = "Staff name is required." });

            if (userEntry.CashCenterEntryId <= 0)
                return Json(new { success = false, message = "Invalid entry reference. Please create/load an entry first." });

            // Auto-calculate totals
            userEntry.Total = userEntry.OpdCash + userEntry.IpdCash + userEntry.ChequeDD
                + userEntry.CardDC + userEntry.Paytm + userEntry.TransferAC + userEntry.TransferHO;
            userEntry.DenominationTotal = (userEntry.Denom2000 * 2000) + (userEntry.Denom500 * 500)
                + (userEntry.Denom200 * 200) + (userEntry.Denom100 * 100) + (userEntry.Denom50 * 50)
                + (userEntry.Denom20 * 20) + (userEntry.Denom10 * 10) + (userEntry.Denom5 * 5)
                + (userEntry.Denom1 * 1);

            _context.CashCenterUserEntries.Add(userEntry);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Staff entry added.", id = userEntry.Id });
        }

        [HttpPut]
        public async Task<IActionResult> UpdateStaffEntry(int id, [FromBody] CashCenterUserEntry userEntry)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            var existing = await _context.CashCenterUserEntries.FindAsync(id);
            if (existing == null) return Json(new { success = false, message = "Staff entry not found." });

            if (userEntry == null)
                return Json(new { success = false, message = "No data provided." });

            existing.StaffName = userEntry.StaffName;
            existing.OpdReceipts = userEntry.OpdReceipts;
            existing.OpdCash = userEntry.OpdCash;
            existing.OpdDiscount = userEntry.OpdDiscount;
            existing.OpdRefund = userEntry.OpdRefund;
            existing.IpdReceipts = userEntry.IpdReceipts;
            existing.IpdCash = userEntry.IpdCash;
            existing.IpdDiscount = userEntry.IpdDiscount;
            existing.IpdRefund = userEntry.IpdRefund;
            existing.Cash = userEntry.Cash;
            existing.ChequeDD = userEntry.ChequeDD;
            existing.CardDC = userEntry.CardDC;
            existing.Paytm = userEntry.Paytm;
            existing.TransferAC = userEntry.TransferAC;
            existing.TransferHO = userEntry.TransferHO;
            existing.Total = userEntry.OpdCash + userEntry.IpdCash + userEntry.ChequeDD
                + userEntry.CardDC + userEntry.Paytm + userEntry.TransferAC + userEntry.TransferHO;
            existing.Denom2000 = userEntry.Denom2000;
            existing.Denom500 = userEntry.Denom500;
            existing.Denom200 = userEntry.Denom200;
            existing.Denom100 = userEntry.Denom100;
            existing.Denom50 = userEntry.Denom50;
            existing.Denom20 = userEntry.Denom20;
            existing.Denom10 = userEntry.Denom10;
            existing.Denom5 = userEntry.Denom5;
            existing.Denom1 = userEntry.Denom1;
            existing.DenominationTotal = (userEntry.Denom2000 * 2000) + (userEntry.Denom500 * 500)
                + (userEntry.Denom200 * 200) + (userEntry.Denom100 * 100) + (userEntry.Denom50 * 50)
                + (userEntry.Denom20 * 20) + (userEntry.Denom10 * 10) + (userEntry.Denom5 * 5)
                + (userEntry.Denom1 * 1);

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Staff entry updated." });
        }

        [HttpDelete]
        public async Task<IActionResult> DeleteStaffEntry(int id)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            var entry = await _context.CashCenterUserEntries.FindAsync(id);
            if (entry != null)
            {
                _context.CashCenterUserEntries.Remove(entry);
                await _context.SaveChangesAsync();
            }
            return Json(new { success = true, message = "Staff entry deleted." });
        }

        [HttpDelete]
        public async Task<IActionResult> DeleteEntry(int id)
        {
            if (!await _authService.HasModuleAccessAsync("CashCenter", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            var entry = await _context.CashCenterEntries.FindAsync(id);
            if (entry != null)
            {
                _context.CashCenterEntries.Remove(entry);
                await _context.SaveChangesAsync();
            }
            return Json(new { success = true, message = "Entry deleted." });
        }

        [HttpGet]
        public async Task<IActionResult> GetEntry(DateTime date)
        {
            var entry = await _context.CashCenterEntries
                .Include(e => e.UserEntries)
                .FirstOrDefaultAsync(e => e.EntryDate.Date == date.Date);
            if (entry == null) return Json(null);
            return Json(new
            {
                entry.Id,
                entry.EntryDate,
                entry.CreatedBy,
                entry.Remarks,
                UserEntries = entry.UserEntries.Select(ue => new
                {
                    ue.Id,
                    ue.CashCenterEntryId,
                    ue.StaffName,
                    ue.OpdReceipts, ue.OpdCash, ue.OpdDiscount, ue.OpdRefund,
                    ue.IpdReceipts, ue.IpdCash, ue.IpdDiscount, ue.IpdRefund,
                    ue.Cash, ue.ChequeDD, ue.CardDC, ue.Paytm, ue.TransferAC, ue.TransferHO,
                    ue.Total, ue.DenominationTotal,
                    ue.Denom2000, ue.Denom500, ue.Denom200, ue.Denom100,
                    ue.Denom50, ue.Denom20, ue.Denom10, ue.Denom5, ue.Denom1
                })
            });
        }
    }
}
