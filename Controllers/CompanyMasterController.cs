using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using System;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;

namespace FrontOfficeERP.Controllers
{
    public class CompanyMasterController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CompanyMasterController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var companies = await _context.CompanyMasters
                .OrderBy(c => c.CompanyName)
                .ToListAsync();

            return View(companies);
        }

        [HttpPost]
        public async Task<IActionResult> Create(string companyName)
        {
            if (!string.IsNullOrWhiteSpace(companyName))
            {
                var exists = await _context.CompanyMasters
                    .AnyAsync(c => c.CompanyName.Trim().ToLower() == companyName.Trim().ToLower());

                if (!exists)
                {
                    _context.CompanyMasters.Add(new CompanyMaster
                    {
                        CompanyName = companyName.Trim()
                    });
                    await _context.SaveChangesAsync();
                }
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, string companyName)
        {
            var company = await _context.CompanyMasters.FindAsync(id);
            if (company != null && !string.IsNullOrWhiteSpace(companyName))
            {
                company.CompanyName = companyName.Trim();
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var company = await _context.CompanyMasters.FindAsync(id);
            if (company != null)
            {
                _context.CompanyMasters.Remove(company);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }
    }
}