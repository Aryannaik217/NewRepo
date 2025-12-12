using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class HrDashboardViewModel
    {
        public int PendingRequests { get; set; }
        public int ApprovedNotJoined { get; set; }
        public int OngoingInternships { get; set; }
        public int EndingSoon { get; set; }

        public List<InternshipRequestItem> PendingInternshipRequests { get; set; } = new();
    }

    public class InternshipRequestItem
    {
        public int RequestId { get; set; }
        public string CandidateName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public string InternshipType { get; set; } = string.Empty;
        public string RequestDate { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
