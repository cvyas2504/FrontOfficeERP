using ClosedXML.Excel;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace FrontOfficeERP.Controllers
{
    public class DutyRosterController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly DutyRosterService _rosterService;
        private readonly AuthService _authService;

        public DutyRosterController(ApplicationDbContext context, DutyRosterService rosterService, AuthService authService)
        {
            _context = context;
            _rosterService = rosterService;
            _authService = authService;
        }

        public async Task<IActionResult> Index(int? month, int? year)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var today = DateTime.Today;
            month = month ?? today.Month;
            year = year ?? today.Year;

            var startDate = new DateTime(year.Value, month.Value, 1);
            var endDate = startDate.AddMonths(1).AddDays(-1);

            var employees = await _context.Employees
                .Where(e => e.IsActive)
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var rosters = await _context.DutyRosters
                .Include(dr => dr.DutyShift)
                .Where(dr => dr.RosterDate >= startDate && dr.RosterDate <= endDate)
                .ToListAsync();

            var days = Enumerable.Range(0, (endDate - startDate).Days + 1)
                .Select(offset => startDate.AddDays(offset))
                .ToList();

            var shifts = await _context.DutyShifts.Where(s => s.IsActive).ToListAsync();

            ViewBag.Employees = employees;
            ViewBag.Rosters = rosters;
            ViewBag.Days = days;
            ViewBag.Shifts = shifts;
            ViewBag.Month = month;
            ViewBag.Year = year;
            ViewBag.StartDate = startDate;
            ViewBag.EndDate = endDate;
            ViewBag.MonthName = startDate.ToString("MMMM yyyy");

            return View();
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> SaveRosterEntry(int employeeId, string date, int? shiftId, string status)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime rosterDate))
                return Json(new { success = false, message = "Invalid date format." });

            try
            {
                await _rosterService.SaveOrUpdateRoster(employeeId, rosterDate, shiftId, status, null);
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error saving roster: " + ex.GetBaseException().Message });
            }
        }

        // ─── REMOVE / INACTIVE EMPLOYEE FROM ROSTER ────────────

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> RemoveEmployee(int employeeId)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            try
            {
                var emp = await _context.Employees.FindAsync(employeeId);
                if (emp == null)
                    return Json(new { success = false, message = "Employee not found." });

                // 1. Mark employee as Inactive
                emp.IsActive = false;
                await _context.SaveChangesAsync();

                // 2. Set all FUTURE roster entries (from today onwards) to "Off"
                var today = DateTime.Today;
                var futureRosters = await _context.DutyRosters
                    .Where(dr => dr.EmployeeId == employeeId && dr.RosterDate >= today)
                    .ToListAsync();

                foreach (var dr in futureRosters)
                {
                    dr.Status = "Off";
                    // Don't set DutyShiftId = 0 — causes FK constraint error
                    dr.UpdatedAt = DateTime.Now;
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Employee '{emp.FullName}' removed from roster. Set as inactive." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> RestoreEmployee(int employeeId)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            try
            {
                var emp = await _context.Employees.FindAsync(employeeId);
                if (emp == null)
                    return Json(new { success = false, message = "Employee not found." });

                emp.IsActive = true;
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Employee '{emp.FullName}' restored as active." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.GetBaseException().Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkGenerate(DateTime startDate, DateTime endDate, int defaultShiftId)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "Create"))
                return RedirectToAction("AccessDenied", "Account");

            try
            {
                await _rosterService.BulkGenerateRoster(startDate, endDate, defaultShiftId);
                TempData["Success"] = "Roster generated successfully!";
                return RedirectToAction("Index", new { month = startDate.Month, year = startDate.Year });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error generating roster: " + ex.GetBaseException().Message;
                return RedirectToAction("Index", new { month = startDate.Month, year = startDate.Year });
            }
        }

        public async Task<IActionResult> ExportExcel(int month, int year)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "View"))
                return RedirectToAction("AccessDenied", "Account");

            try
            {
                var startDate = new DateTime(year, month, 1);
                var endDate = startDate.AddMonths(1).AddDays(-1);
                var bytes = await _rosterService.ExportToExcel(startDate, endDate, "");

                return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"Duty_Roster_{startDate:MMMM_yyyy}.xlsx");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error exporting Excel: " + ex.GetBaseException().Message;
                return RedirectToAction("Index", new { month, year });
            }
        }

        public async Task<IActionResult> ExportPdf(int month, int year)
        {
            if (!await _authService.HasModuleAccessAsync("DutyRoster", "View"))
                return RedirectToAction("AccessDenied", "Account");

            try
            {
                var startDate = new DateTime(year, month, 1);
                var endDate = startDate.AddMonths(1).AddDays(-1);

                var employees = await _context.Employees.Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync();
                var rosters = await _context.DutyRosters.Include(dr => dr.DutyShift).Where(dr => dr.RosterDate >= startDate && dr.RosterDate <= endDate).ToListAsync();
                var days = Enumerable.Range(0, (endDate - startDate).Days + 1).Select(offset => startDate.AddDays(offset)).ToList();
                var dayNames = new[] { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };

                QuestPDF.Settings.License = LicenseType.Community;

                var document = Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4.Landscape());
                        page.Margin((float)0.8, Unit.Centimetre);
                        page.Header().Element(compose =>
                        {
                            compose.Row(row =>
                            {
                                row.RelativeItem().AlignCenter().Element(c => c
                                    .Text($"Duty Roster Front Office Month Of {startDate:MMMM yyyy}")
                                    .FontSize(16).Bold().FontColor(Colors.Blue.Darken2));
                            });
                            compose.PaddingBottom(5);
                        });
                        page.Footer().AlignCenter().Element(compose =>
                        {
                            compose.Text($"Developed by Chetan | FrontOffice ERP | Generated: {DateTime.Now:dd-MMM-yyyy hh:mm tt}")
                                .FontSize(7).FontColor(Colors.Grey.Medium);
                        });

                        page.Content().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(120);
                                for (int i = 0; i < days.Count; i++) columns.ConstantColumn(55);
                            });

                            // Header row - Day names
                            table.Header(header =>
                            {
                                header.Cell().Element(c => CellStyle(c, "EMPLOYEE", Colors.Grey.Darken2));
                                for (int i = 0; i < days.Count; i++)
                                {
                                    var day = days[i];
                                    header.Cell().Element(c => CellStyle(c, dayNames[(int)day.DayOfWeek], Colors.Grey.Darken2));
                                }
                            });

                            // Date row
                            table.Cell().Element(c => CellStyle(c, "DATE", Colors.Grey.Lighten2));
                            for (int i = 0; i < days.Count; i++)
                            {
                                table.Cell().Element(c => CellStyle(c, days[i].Day.ToString(), Colors.Grey.Lighten2));
                            }

                            // Employee rows
                            foreach (var emp in employees)
                            {
                                table.Cell().Element(c => CellStyle(c, emp.FullName.ToUpper(), Colors.White));

                                foreach (var day in days)
                                {
                                    var roster = rosters.FirstOrDefault(r => r.EmployeeId == emp.Id && r.RosterDate.Date == day.Date);
                                    var text = "";
                                    if (roster != null)
                                    {
                                        text = roster.Status switch { "Off" => "OFF", "Leave" => "L", _ => roster.DutyShift?.DisplayText ?? "" };
                                    }
                                    var bgColor = roster?.Status switch { "Off" => Colors.Grey.Lighten3, "Leave" => Colors.Yellow.Lighten3, _ => Colors.White };

                                    table.Cell().Element(c => CellStyle(c, text, bgColor));
                                }
                            }
                        });
                    });
                });

                var pdfBytes = document.GeneratePdf();
                return File(pdfBytes, "application/pdf", $"Duty_Roster_{startDate:MMMM_yyyy}.pdf");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error exporting PDF: " + ex.GetBaseException().Message;
                return RedirectToAction("Index", new { month, year });
            }
        }

        static void CellStyle(IContainer container, string text, QuestPDF.Infrastructure.Color bgColor)
        {
            container
                .Border(1)
                .Background(bgColor)
                .Padding(2)
                .AlignCenter()
                .Text(text)
                .FontSize(7);
        }
    }
}
