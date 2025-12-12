using System;
using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class HrPendingRequestRow
    {
        public int RequestID { get; set; }
        public string CandidateName { get; set; } = string.Empty;
        public string CandidateEmail { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public string InternshipType { get; set; } = string.Empty;
        public DateTime? RequestedStartDate { get; set; }
        public DateTime? RequestedEndDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public string CurrentStatus { get; set; } = string.Empty;
    }

    public class HrDashboardViewModel
    {
        public int PendingRequestsCount { get; set; }
        public int ApprovedNotJoinedCount { get; set; }
        public int OngoingInternshipsCount { get; set; }
        public int EndingSoonCount { get; set; }

        // List used by the "Pending Internship Requests" table
        public IEnumerable<HrPendingRequestRow> PendingRequests { get; set; }
            = new List<HrPendingRequestRow>();
    }
}
