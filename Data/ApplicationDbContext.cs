using FrontOfficeERP.Models;
using Microsoft.EntityFrameworkCore;

namespace FrontOfficeERP.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<ApplicationUser> Users { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<DutyShift> DutyShifts { get; set; }
        public DbSet<DutyRoster> DutyRosters { get; set; }
        public DbSet<TaskMaster> TaskMasters { get; set; }
        public DbSet<TaskAssignment> TaskAssignments { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<UserModuleAccess> UserModuleAccesses { get; set; }
        public DbSet<CashCenterEntry> CashCenterEntries { get; set; }
        public DbSet<CashCenterUserEntry> CashCenterUserEntries { get; set; }
        public DbSet<CashReport> CashReports { get; set; }
        public DbSet<CashReportTransaction> CashReportTransactions { get; set; }
        public DbSet<CashReportCounter> CashReportCounters { get; set; }
        public DbSet<CashReportCompanyOutstanding> CashReportCompanyOutstandings { get; set; }
        public DbSet<CashReportStaffCollection> CashReportStaffCollections { get; set; }
        public DbSet<LiveNotification> LiveNotifications { get; set; }
        public DbSet<CompanyMaster> CompanyMasters { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User -> Employee
            modelBuilder.Entity<ApplicationUser>()
                .HasOne(u => u.Employee)
                .WithMany()
                .HasForeignKey(u => u.EmployeeId)
                .OnDelete(DeleteBehavior.SetNull);

            // Employee -> DutyShift
            modelBuilder.Entity<Employee>()
                .HasOne(e => e.DutyShift)
                .WithMany(s => s.Employees)
                .HasForeignKey(e => e.DutyShiftId)
                .OnDelete(DeleteBehavior.SetNull);

            // DutyRoster -> Employee
            modelBuilder.Entity<DutyRoster>()
                .HasOne(dr => dr.Employee)
                .WithMany()
                .HasForeignKey(dr => dr.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            // DutyRoster -> DutyShift
            modelBuilder.Entity<DutyRoster>()
                .HasOne(dr => dr.DutyShift)
                .WithMany()
                .HasForeignKey(dr => dr.DutyShiftId)
                .OnDelete(DeleteBehavior.Restrict);

            // TaskAssignment -> TaskMaster
            modelBuilder.Entity<TaskAssignment>()
                .HasOne(ta => ta.TaskMaster)
                .WithMany(tm => tm.TaskAssignments)
                .HasForeignKey(ta => ta.TaskMasterId)
                .OnDelete(DeleteBehavior.Cascade);

            // TaskAssignment -> Employee
            modelBuilder.Entity<TaskAssignment>()
                .HasOne(ta => ta.Employee)
                .WithMany(e => e.TaskAssignments)
                .HasForeignKey(ta => ta.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            // TaskAssignment -> AssignedBy User
            modelBuilder.Entity<TaskAssignment>()
                .HasOne(ta => ta.AssignedByUser)
                .WithMany()
                .HasForeignKey(ta => ta.AssignedBy)
                .OnDelete(DeleteBehavior.SetNull);

            // ChatMessage -> Sender (NoAction to match SQL Server constraint)
            modelBuilder.Entity<ChatMessage>()
                .HasOne(cm => cm.Sender)
                .WithMany()
                .HasForeignKey(cm => cm.SenderId)
                .OnDelete(DeleteBehavior.NoAction);

            // ChatMessage -> Receiver
            modelBuilder.Entity<ChatMessage>()
                .HasOne(cm => cm.Receiver)
                .WithMany()
                .HasForeignKey(cm => cm.ReceiverId)
                .OnDelete(DeleteBehavior.SetNull);

            // UserModuleAccess -> User
            modelBuilder.Entity<UserModuleAccess>()
                .HasOne(uma => uma.User)
                .WithMany(u => u.ModuleAccesses)
                .HasForeignKey(uma => uma.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // CashCenterUserEntry -> CashCenterEntry
            modelBuilder.Entity<CashCenterUserEntry>()
                .HasOne(ue => ue.CashCenterEntry)
                .WithMany(e => e.UserEntries)
                .HasForeignKey(ue => ue.CashCenterEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            // Unique index for CashCenterEntry date
            modelBuilder.Entity<CashCenterEntry>()
                .HasIndex(e => e.EntryDate)
                .IsUnique();

            // Unique index for employee code
            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.EmployeeCode)
                .IsUnique();

            // Unique index for username
            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => u.Username)
                .IsUnique();

            // Unique index for user+module (one access record per user per module)
            modelBuilder.Entity<UserModuleAccess>()
                .HasIndex(uma => new { uma.UserId, uma.ModuleName })
                .IsUnique();

            // Indexes for performance
            modelBuilder.Entity<DutyRoster>()
                .HasIndex(dr => new { dr.RosterDate, dr.EmployeeId });

            modelBuilder.Entity<ChatMessage>()
                .HasIndex(cm => cm.SentAt);

            // CashReport -> Transactions (Cascade)
            modelBuilder.Entity<CashReportTransaction>()
                .HasOne(t => t.CashReport)
                .WithMany(r => r.Transactions)
                .HasForeignKey(t => t.CashReportId)
                .OnDelete(DeleteBehavior.Cascade);

            // CashReport -> Counters (Cascade)
            modelBuilder.Entity<CashReportCounter>()
                .HasOne(c => c.CashReport)
                .WithMany(r => r.Counters)
                .HasForeignKey(c => c.CashReportId)
                .OnDelete(DeleteBehavior.Cascade);

            // CashReport -> CompanyOutstandings (Cascade)
            modelBuilder.Entity<CashReportCompanyOutstanding>()
                .HasOne(co => co.CashReport)
                .WithMany(r => r.CompanyOutstandings)
                .HasForeignKey(co => co.CashReportId)
                .OnDelete(DeleteBehavior.Cascade);

            // CashReport -> StaffCollections (Cascade)
            modelBuilder.Entity<CashReportStaffCollection>()
                .HasOne(sc => sc.CashReport)
                .WithMany(r => r.StaffCollections)
                .HasForeignKey(sc => sc.CashReportId)
                .OnDelete(DeleteBehavior.Cascade);

            // Index for CashReport date
            modelBuilder.Entity<CashReport>()
                .HasIndex(r => r.ReportDate)
                .IsUnique();

            // CompanyMaster: unique company name, unique sort order
            modelBuilder.Entity<CompanyMaster>()
                .HasIndex(cm => cm.CompanyName)
                .IsUnique();

            // Seed Default Admin User (password: Admin@123)
            // IsAdmin = true, Id = 1
            modelBuilder.Entity<ApplicationUser>().HasData(new ApplicationUser
            {
                Id = 1,
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                Email = "admin@frontoffice.com",
                IsAdmin = true,
                IsActive = true,
                CreatedAt = DateTime.Now
            });

            // Seed default shifts
            modelBuilder.Entity<DutyShift>().HasData(
                new DutyShift { Id = 1, ShiftName = "Morning", StartTime = "08:00", EndTime = "16:00", DisplayText = "8 TO 4", ShiftType = "Morning", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 2, ShiftName = "Afternoon", StartTime = "14:00", EndTime = "22:00", DisplayText = "2 TO 8", ShiftType = "Evening", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 3, ShiftName = "Night", StartTime = "20:00", EndTime = "04:00", DisplayText = "8 TO 8", ShiftType = "Night", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 4, ShiftName = "Short Morning", StartTime = "08:00", EndTime = "14:00", DisplayText = "8 TO 2", ShiftType = "Morning", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 5, ShiftName = "General 9:30-5:30", StartTime = "09:30", EndTime = "17:30", DisplayText = "9.30 TO 5.30", ShiftType = "General", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 6, ShiftName = "12-8 Shift", StartTime = "12:00", EndTime = "20:00", DisplayText = "12 TO 8", ShiftType = "Evening", IsActive = true, CreatedAt = DateTime.Now },
                new DutyShift { Id = 7, ShiftName = "9:30-3:30", StartTime = "09:30", EndTime = "15:30", DisplayText = "9.30 TO 3.30", ShiftType = "General", IsActive = true, CreatedAt = DateTime.Now }
            );

            // Auto-configure precision for ALL decimal properties across all entities
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    if (property.ClrType == typeof(decimal))
                    {
                        property.SetPrecision(18);
                        property.SetScale(2);
                    }
                }
            }
        }
    }
}
