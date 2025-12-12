using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class MentorDashboardViewModel
    {
        public int MyActiveInterns { get; set; }
        public int InternsEndingSoon { get; set; }
        public int PendingDocumentApprovals { get; set; }
        public int PendingFeedbacks { get; set; }

        public List<MentorInternItem> MyInterns { get; set; } = new();
    }

    public class MentorInternItem
    {
        public int InternId { get; set; }
        public string InternName { get; set; } = string.Empty;
        public string InternshipType { get; set; } = string.Empty;
        public string StartDate { get; set; } = string.Empty;
        public string EndDate { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
