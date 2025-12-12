using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class DepartmentHeadDashboardViewModel
    {
        public int TotalInternsInDepartment { get; set; }
        public int MentorsInDepartment { get; set; }
        public int InternshipsEndingSoon { get; set; }
        public int PendingEvaluations { get; set; }

        public List<DepartmentInternItem> DepartmentInterns { get; set; } = new();
        public List<MentorLoadItem> MentorLoads { get; set; } = new();
    }

    public class DepartmentInternItem
    {
        public int InternId { get; set; }
        public string InternName { get; set; } = string.Empty;
        public string InternshipType { get; set; } = string.Empty;
        public string MentorName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string StartDate { get; set; } = string.Empty;
        public string EndDate { get; set; } = string.Empty;
    }

    public class MentorLoadItem
    {
        public string MentorName { get; set; } = string.Empty;
        public int InternCount { get; set; }
    }
}
