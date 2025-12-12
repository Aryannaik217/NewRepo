using System;
using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveRoles { get; set; }
        public int ActiveDepartments { get; set; }
        public int ActiveInterns { get; set; }

        public List<ApprovalItem> RecentApprovals { get; set; } = new();
    }

    public class ApprovalItem
    {
        public int RequestId { get; set; }
        public string ActionStatus { get; set; } = string.Empty;
        public string ActionTakenByName { get; set; } = string.Empty;
        public DateTime ActionTakenOn { get; set; }
        public string Comments { get; set; } = string.Empty;
    }
}
