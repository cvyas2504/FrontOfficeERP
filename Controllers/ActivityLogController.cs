using Microsoft.AspNetCore.Mvc;
using FrontOfficeERP.Services;
using FrontOfficeERP.Models;
using System;
using System.Threading.Tasks;

namespace FrontOfficeERP.Controllers
{
    public class ActivityLogController : Controller
    {
        private readonly ActivityLoggingService _activityService;

        public ActivityLogController(ActivityLoggingService activityService)
        {
            _activityService = activityService;
        }

        // GET: /ActivityLog
        public async Task<IActionResult> Index(
            string userName = null,
            string action = null,
            string tableName = null,
            string ipAddress = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int page = 1)
        {
            int pageSize = 50;

            var logs = await _activityService.GetActivityLogsAsync(userName, action, tableName, ipAddress, fromDate, toDate, page, pageSize);
            var totalCount = await _activityService.GetActivityCountAsync(userName, action, tableName, ipAddress, fromDate, toDate);

            ViewBag.UserName = userName;
            ViewBag.Action = action;
            ViewBag.TableName = tableName;
            ViewBag.IPAddress = ipAddress;
            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

            // For dropdown filters
            ViewBag.UserNames = await _activityService.GetDistinctUserNamesAsync();
            ViewBag.TableNames = await _activityService.GetDistinctTableNamesAsync();
            ViewBag.IPAddresses = await _activityService.GetDistinctIpAddressesAsync();

            return View(logs);
        }

        // POST: /ActivityLog/ClearOld
        [HttpPost]
        public async Task<IActionResult> ClearOld(int daysToKeep = 90)
        {
            await _activityService.CleanOldLogsAsync(daysToKeep);
            return RedirectToAction("Index");
        }
    }
}
