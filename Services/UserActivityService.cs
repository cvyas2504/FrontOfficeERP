using Microsoft.EntityFrameworkCore;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using System;
using System.Threading.Tasks;

namespace FrontOfficeERP.Services
{
    public class UserActivityService
    {
        private readonly ApplicationDbContext _context;

        public UserActivityService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task LogActivityAsync(string userName, string action, string tableName = null, string description = null, string ipAddress = null)
        {
            try
            {
                var log = new UserActivityLog
                {
                    UserName = userName ?? "System",
                    Action = action,
                    TableName = tableName,
                    Description = description,
                    IPAddress = ipAddress,
                    CreatedAt = DateTime.Now
                };

                _context.UserActivityLogs.Add(log);
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Silent fail - don't break the main operation
            }
        }
    }
}
