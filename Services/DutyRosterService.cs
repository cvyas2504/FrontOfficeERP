using ClosedXML.Excel;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Services
{
    public class DutyRosterService
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        public DutyRosterService(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        public async Task<List<DutyRoster>> GetRosterByDateRange(DateTime startDate, DateTime endDate)
        {
            return await _context.DutyRosters
                .Include(dr => dr.Employee)
                .Include(dr => dr.DutyShift)
                .Where(dr => dr.RosterDate >= startDate && dr.RosterDate <= endDate)
                .OrderBy(dr => dr.RosterDate)
                .ThenBy(dr => dr.Employee.FullName)
                .ToListAsync();
        }

        public async Task<List<DutyRoster>> GetTodayRoster()
        {
            var today = DateTime.Today;
            return await _context.DutyRosters
                .Include(dr => dr.Employee)
                .Include(dr => dr.DutyShift)
                .Where(dr => dr.RosterDate == today)
                .OrderBy(dr => dr.Employee.FullName)
                .ToListAsync();
        }

        public async Task<byte[]> ExportToExcel(DateTime startDate, DateTime endDate, string exportPath)
        {
            var rosters = await GetRosterByDateRange(startDate, endDate);
            var employees = rosters.Select(r => r.Employee).DistinctBy(e => e.Id).OrderBy(e => e.FullName).ToList();
            var days = Enumerable.Range(0, (endDate - startDate).Days + 1)
                .Select(offset => startDate.AddDays(offset)).ToList();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Duty Roster");

            // Title
            worksheet.Cell("B2").Value = $"Duty Roster Front Office Month of {startDate:MMMM yyyy}";
            worksheet.Cell("B2").Style.Font.Bold = true;
            worksheet.Cell("B2").Style.Font.FontSize = 16;

            // Day names row
            worksheet.Cell("B4").Value = "DAY";
            var dateNames = new[] { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };
            for (int i = 0; i < days.Count; i++)
            {
                var col = i + 3; // C onwards
                var cell = worksheet.Cell(4, col);
                cell.Value = dateNames[(int)days[i].DayOfWeek];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.DarkGray;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            // Date row
            worksheet.Cell("B5").Value = "DATE";
            worksheet.Cell("B5").Style.Font.Bold = true;
            for (int i = 0; i < days.Count; i++)
            {
                var col = i + 3;
                var cell = worksheet.Cell(5, col);
                cell.Value = days[i].Day;
                cell.Style.Font.Bold = true;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            // Employee rows
            for (int e = 0; e < employees.Count; e++)
            {
                var row = 6 + e;
                worksheet.Cell(row, 2).Value = employees[e].FullName.ToUpper();
                worksheet.Cell(row, 2).Style.Font.Bold = true;

                for (int d = 0; d < days.Count; d++)
                {
                    var col = d + 3;
                    var roster = rosters.FirstOrDefault(r =>
                        r.EmployeeId == employees[e].Id && r.RosterDate.Date == days[d].Date);

                    var cell = worksheet.Cell(row, col);
                    if (roster != null)
                    {
                        if (roster.Status == "Off")
                        {
                            cell.Value = "OFF";
                            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
                        }
                        else if (roster.Status == "Leave")
                        {
                            cell.Value = "L";
                            cell.Style.Fill.BackgroundColor = XLColor.LightYellow;
                        }
                        else
                        {
                            cell.Value = roster.DutyShift?.DisplayText ?? "";
                        }
                    }
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }
            }

            // Auto-fit columns
            worksheet.Column(2).Width = 18;
            for (int i = 3; i < days.Count + 3; i++)
            {
                worksheet.Column(i).Width = 12;
            }

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        public async Task SaveOrUpdateRoster(int employeeId, DateTime date, int? shiftId, string status, string? notes)
        {
            // Ensure we never use shiftId=0 — it violates FK constraint
            int? safeShiftId = (shiftId.HasValue && shiftId.Value > 0) ? shiftId : null;

            var existing = await _context.DutyRosters
                .FirstOrDefaultAsync(dr => dr.EmployeeId == employeeId && dr.RosterDate == date);

            if (existing != null)
            {
                if (safeShiftId.HasValue)
                    existing.DutyShiftId = safeShiftId.Value;
                existing.Status = status;
                existing.Notes = notes;
                existing.UpdatedAt = DateTime.Now;
            }
            else
            {
                // For new entries, must have a valid shift (not 0 — FK constraint)
                int resolvedShiftId = safeShiftId ?? await _context.DutyShifts.Where(s => s.IsActive).Select(s => s.Id).FirstOrDefaultAsync();
                if (resolvedShiftId <= 0)
                    resolvedShiftId = 1; // fallback to first seeded shift

                var roster = new DutyRoster
                {
                    EmployeeId = employeeId,
                    RosterDate = date,
                    DutyShiftId = resolvedShiftId,
                    Status = status,
                    Notes = notes,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.DutyRosters.Add(roster);
            }

            await _context.SaveChangesAsync();
        }

        public async Task BulkGenerateRoster(DateTime startDate, DateTime endDate, int defaultShiftId)
        {
            var employees = await _context.Employees.Where(e => e.IsActive).ToListAsync();
            var days = Enumerable.Range(0, (endDate - startDate).Days + 1)
                .Select(offset => startDate.AddDays(offset)).ToList();

            foreach (var emp in employees)
            {
                foreach (var day in days)
                {
                    var exists = await _context.DutyRosters
                        .AnyAsync(dr => dr.EmployeeId == emp.Id && dr.RosterDate == day);

                    if (!exists)
                    {
                        // Weekly off logic (Sunday off by default)
                        string status = day.DayOfWeek == DayOfWeek.Sunday ? "Off" : "Working";
                        // Never use 0 for DutyShiftId — FK constraint requires valid shift
                        int shiftId = emp.DutyShiftId ?? defaultShiftId;
                        if (shiftId <= 0) shiftId = 1; // fallback

                        _context.DutyRosters.Add(new DutyRoster
                        {
                            EmployeeId = emp.Id,
                            RosterDate = day,
                            DutyShiftId = shiftId,
                            Status = status,
                            CreatedAt = DateTime.Now,
                            UpdatedAt = DateTime.Now
                        });
                    }
                }
            }
            await _context.SaveChangesAsync();
        }
    }
}
