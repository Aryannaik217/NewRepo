using System;

namespace Intern_Managment.Models.Dashboard
{
    public class ApprovedRequestRow
    {
        public int RequestID { get; set; }
        public string CandidateName { get; set; } = "";
        public string CandidateEmail { get; set; } = "";
        public string CandidatePhone { get; set; } = "";    // phone
        public string InternshipType { get; set; } = "";
        public string DepartmentName { get; set; } = "";
        public DateTime? RequestedStartDate { get; set; }
        public DateTime? RequestedEndDate { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
