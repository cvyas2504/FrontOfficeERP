using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using System;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using FrontOfficeERP.Services;

namespace FrontOfficeERP.Controllers
{
    public class CompanyMasterController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AuthService _authService;

        public CompanyMasterController(ApplicationDbContext context, AuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        public async Task<IActionResult> Index()
        {
            if (!await _authService.HasModuleAccessAsync("CompanyMaster", "View"))
                return RedirectToAction("AccessDenied", "Account");

            var companies = await _context.CompanyMasters
                .OrderBy(c => c.CompanyName)
                .ToListAsync();

            return View(companies);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string companyName)
        {
            if (!await _authService.HasModuleAccessAsync("CompanyMaster", "Create"))
                return Json(new { success = false, message = "Access denied." });

            if (!string.IsNullOrWhiteSpace(companyName))
            {
                var exists = await _context.CompanyMasters
                    .AnyAsync(c => c.CompanyName.Trim().ToLower() == companyName.Trim().ToLower());

                if (!exists)
                {
                    _context.CompanyMasters.Add(new CompanyMaster
                    {
                        CompanyName = companyName.Trim(),
                        CreatedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                    TempData["SuccessMsg"] = "Company added successfully.";
                }
                else
                {
                    TempData["ErrorMsg"] = "Company name already exists.";
                }
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, string companyName)
        {
            if (!await _authService.HasModuleAccessAsync("CompanyMaster", "Edit"))
                return Json(new { success = false, message = "Access denied." });

            var company = await _context.CompanyMasters.FindAsync(id);
            if (company != null && !string.IsNullOrWhiteSpace(companyName))
            {
                var dup = await _context.CompanyMasters
                    .AnyAsync(c => c.Id != id && c.CompanyName.Trim().ToLower() == companyName.Trim().ToLower());
                if (dup)
                {
                    TempData["ErrorMsg"] = "Company name already exists.";
                    return RedirectToAction(nameof(Index));
                }
                company.CompanyName = companyName.Trim();
                await _context.SaveChangesAsync();
                TempData["SuccessMsg"] = "Company updated successfully.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _authService.HasModuleAccessAsync("CompanyMaster", "Delete"))
                return Json(new { success = false, message = "Access denied." });

            try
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
            }
            catch (Exception ex)
            {
                TempData["ErrorMsg"] = "Cannot delete company: " + ex.GetBaseException().Message;
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
