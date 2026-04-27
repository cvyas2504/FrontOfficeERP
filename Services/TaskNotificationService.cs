using Microsoft.EntityFrameworkCore;
using FrontOfficeERP.Data;
using FrontOfficeERP.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FrontOfficeERP.Services
{
    public class TaskNotificationService
    {
        private readonly ApplicationDbContext _context;

        public TaskNotificationService(ApplicationDbContext context)
        {
            _context = context;
        }

        // =============================================
        // CREATE NOTIFICATION
        // =============================================

        /// <summary>
        /// Create a task notification and save to database.
        /// </summary>
        public async Task<TaskNotification> CreateAsync(TaskNotification notification)
        {
            try
            {
                notification.CreatedAt = DateTime.Now;
                notification.IsRead = false;
                _context.TaskNotifications.Add(notification);
                await _context.SaveChangesAsync();
                return notification;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TaskNotif] Create failed: {ex.Message}");
                return notification;
            }
        }

        /// <summary>
        /// Quick method to create a task assigned notification.
        /// </summary>
        public async Task<TaskNotification> NotifyTaskAssignedAsync(
            int assignedToUserId, string assignedToName,
            int createdByUserId, string createdByName,
            string title, string description,
            string module = "General",
            string actionUrl = "",
            DateTime? dueDate = null,
            string priority = "Medium")
        {
            var notif = new TaskNotification
            {
                AssignedToUserId = assignedToUserId,
                AssignedToName = assignedToName,
                CreatedByUserId = createdByUserId,
                CreatedByName = createdByName,
                Title = title,
                Description = description,
                NotificationType = "TaskAssigned",
                Module = module,
                ActionUrl = actionUrl,
                DueDate = dueDate,
                Priority = priority
            };

            return await CreateAsync(notif);
        }

        /// <summary>
        /// Quick method to create a task updated notification.
        /// </summary>
        public async Task<TaskNotification> NotifyTaskUpdatedAsync(
            int assignedToUserId, string assignedToName,
            int updatedByUserId, string updatedByName,
            string title, string description,
            string module = "General",
            string actionUrl = "")
        {
            var notif = new TaskNotification
            {
                AssignedToUserId = assignedToUserId,
                AssignedToName = assignedToName,
                CreatedByUserId = updatedByUserId,
                CreatedByName = updatedByName,
                Title = title,
                Description = description,
                NotificationType = "TaskUpdated",
                Module = module,
                ActionUrl = actionUrl,
                Priority = "Medium"
            };

            return await CreateAsync(notif);
        }

        /// <summary>
        /// Quick method for task completion notification.
        /// </summary>
        public async Task<TaskNotification> NotifyTaskCompletedAsync(
            int assignedToUserId, string assignedToName,
            int completedByUserId, string completedByName,
            string title, string actionUrl = "")
        {
            var notif = new TaskNotification
            {
                AssignedToUserId = assignedToUserId,
                AssignedToName = assignedToName,
                CreatedByUserId = completedByUserId,
                CreatedByName = completedByName,
                Title = title,
                Description = $"Task '{title}' has been completed by {completedByName}.",
                NotificationType = "TaskCompleted",
                Module = "Task",
                ActionUrl = actionUrl,
                Priority = "Low"
            };

            return await CreateAsync(notif);
        }

        // =============================================
        // GET NOTIFICATIONS
        // =============================================

        /// <summary>
        /// Get notifications for a specific user (unread first, then newest first).
        /// </summary>
        public async Task<List<TaskNotification>> GetUserNotificationsAsync(int userId, int page = 1, int pageSize = 20)
        {
            return await _context.TaskNotifications
                .Where(n => n.AssignedToUserId == userId)
                .OrderByDescending(n => n.IsRead)      // Unread first
                .ThenByDescending(n => n.CreatedAt)   // Newest first
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        /// <summary>
        /// Get unread notifications for a user.
        /// </summary>
        public async Task<List<TaskNotification>> GetUnreadAsync(int userId)
        {
            return await _context.TaskNotifications
                .Where(n => n.AssignedToUserId == userId && !n.IsRead)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }

        /// <summary>
        /// Get unread count for a user.
        /// </summary>
        public async Task<int> GetUnreadCountAsync(int userId)
        {
            return await _context.TaskNotifications
                .CountAsync(n => n.AssignedToUserId == userId && !n.IsRead);
        }

        /// <summary>
        /// Get notification by ID.
        /// </summary>
        public async Task<TaskNotification?> GetByIdAsync(int id)
        {
            return await _context.TaskNotifications.FindAsync(id);
        }

        // =============================================
        // MARK AS READ
        // =============================================

        /// <summary>
        /// Mark a single notification as read.
        /// </summary>
        public async Task MarkAsReadAsync(int notificationId, int userId)
        {
            var notif = await _context.TaskNotifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.AssignedToUserId == userId);
            if (notif != null && !notif.IsRead)
            {
                notif.IsRead = true;
                notif.ReadAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Mark all notifications as read for a user.
        /// </summary>
        public async Task MarkAllAsReadAsync(int userId)
        {
            var unread = await _context.TaskNotifications
                .Where(n => n.AssignedToUserId == userId && !n.IsRead)
                .ToListAsync();

            foreach (var notif in unread)
            {
                notif.IsRead = true;
                notif.ReadAt = DateTime.Now;
            }

            if (unread.Count > 0)
                await _context.SaveChangesAsync();
        }

        // =============================================
        // DELETE
        // =============================================

        /// <summary>
        /// Delete a notification.
        /// </summary>
        public async Task DeleteAsync(int notificationId, int userId)
        {
            var notif = await _context.TaskNotifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.AssignedToUserId == userId);
            if (notif != null)
            {
                _context.TaskNotifications.Remove(notif);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Clean old read notifications (keep last 90 days).
        /// </summary>
        public async Task CleanupOldNotificationsAsync(int daysToKeep = 90)
        {
            var cutoff = DateTime.Now.AddDays(-daysToKeep);
            var old = await _context.TaskNotifications
                .Where(n => n.IsRead && n.CreatedAt < cutoff)
                .ToListAsync();

            if (old.Count > 0)
            {
                _context.TaskNotifications.RemoveRange(old);
                await _context.SaveChangesAsync();
                Console.WriteLine($"[TaskNotif] Cleaned {old.Count} old notifications.");
            }
        }
    }
}
