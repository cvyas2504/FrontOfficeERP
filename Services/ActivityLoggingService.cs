using Microsoft.EntityFrameworkCore;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FrontOfficeERP.Services
{
    public class ActivityLoggingService
    {
        private readonly ApplicationDbContext _context;

        public ActivityLoggingService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task LogActivityAsync(UserActivityLog log)
        {
            try
            {
                if (log.CreatedAt == default) log.CreatedAt = DateTime.Now;
                _context.UserActivityLogs.Add(log);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ActivityLog] Failed to save: {ex.Message}");
            }
        }

        public async Task<List<UserActivityLog>> GetActivityLogsAsync(
            string userName = null,
            string action = null,
            string tableName = null,
            string ipAddress = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int page = 1,
            int pageSize = 50)
        {
            var query = _context.UserActivityLogs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(userName))
                query = query.Where(l => l.UserName.Contains(userName));

            if (!string.IsNullOrWhiteSpace(action))
                query = query.Where(l => l.Action.Contains(action));

            if (!string.IsNullOrWhiteSpace(tableName))
                query = query.Where(l => l.TableName == tableName);

            if (!string.IsNullOrWhiteSpace(ipAddress))
                query = query.Where(l => l.IPAddress.Contains(ipAddress));

            if (fromDate.HasValue)
                query = query.Where(l => l.CreatedAt >= fromDate.Value);

            if (toDate.HasValue)
            {
                var end = toDate.Value.AddDays(1);
                query = query.Where(l => l.CreatedAt < end);
            }

            return await query
                .OrderByDescending(l => l.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        public async Task<int> GetActivityCountAsync(
            string userName = null,
            string action = null,
            string tableName = null,
            string ipAddress = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            var query = _context.UserActivityLogs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(userName))
                query = query.Where(l => l.UserName.Contains(userName));

            if (!string.IsNullOrWhiteSpace(action))
                query = query.Where(l => l.Action.Contains(action));

            if (!string.IsNullOrWhiteSpace(tableName))
                query = query.Where(l => l.TableName == tableName);

            if (!string.IsNullOrWhiteSpace(ipAddress))
                query = query.Where(l => l.IPAddress.Contains(ipAddress));

            if (fromDate.HasValue)
                query = query.Where(l => l.CreatedAt >= fromDate.Value);

            if (toDate.HasValue)
            {
                var end = toDate.Value.AddDays(1);
                query = query.Where(l => l.CreatedAt < end);
            }

            return await query.CountAsync();
        }

        public async Task<List<string>> GetDistinctUserNamesAsync()
        {
            return await _context.UserActivityLogs
                .Select(l => l.UserName)
                .Distinct()
                .OrderBy(u => u)
                .ToListAsync();
        }

        public async Task<List<string>> GetDistinctTableNamesAsync()
        {
            return await _context.UserActivityLogs
                .Select(l => l.TableName)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();
        }

        public async Task<List<string>> GetDistinctIpAddressesAsync()
        {
            return await _context.UserActivityLogs
                .Select(l => l.IPAddress)
                .Distinct()
                .OrderBy(ip => ip)
                .ToListAsync();
        }

        public async Task CleanOldLogsAsync(int daysToKeep = 90)
        {
            var cutoff = DateTime.Now.AddDays(-daysToKeep);
            var oldLogs = await _context.UserActivityLogs
                .Where(l => l.CreatedAt < cutoff)
                .ToListAsync();
            if (oldLogs.Count > 0)
            {
                _context.UserActivityLogs.RemoveRange(oldLogs);
                await _context.SaveChangesAsync();
            }
        }
    }
}
