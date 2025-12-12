using System.Collections.Generic;

namespace Intern_Managment.Models.Dashboard
{
    public class InternDashboardViewModel
    {
        public string InternName { get; set; } = string.Empty;
        public string InternshipType { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public string MentorName { get; set; } = string.Empty;
        public string StartDate { get; set; } = string.Empty;
        public string EndDate { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;

        public List<InternDocumentItem> Documents { get; set; } = new();
        public List<InternApprovalItem> Approvals { get; set; } = new();
    }

    public class InternDocumentItem
    {
        public string DocumentName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string UploadedOn { get; set; } = string.Empty;
    }

    public class InternApprovalItem
    {
        public string Action { get; set; } = string.Empty;
        public string PerformedBy { get; set; } = string.Empty;
        public string PerformedOn { get; set; } = string.Empty;
        public string Comments { get; set; } = string.Empty;
    }
}
