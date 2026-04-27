namespace FrontOfficeERP.Models
{
    public class DashboardViewModel
    {
        public int TotalEmployees { get; set; }
        public int ActiveEmployees { get; set; }
        public int InactiveEmployees { get; set; }
        public int TotalTasks { get; set; }
        public int PendingTasks { get; set; }
        public int InProgressTasks { get; set; }
        public int CompletedTasks { get; set; }
        public int OverdueTasks { get; set; }
        public int TotalUsers { get; set; }
        public int TodayDutyCount { get; set; }
        public List<TaskAssignment>? RecentTasks { get; set; }
        public List<DutyRoster>? TodayRoster { get; set; }
    }
}
