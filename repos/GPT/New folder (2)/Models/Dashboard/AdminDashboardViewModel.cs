namespace Intern_Managment.Models.Dashboard
{
    public class AdminDashboardViewModel
    {
        // Dashboard number cards
        public int TotalUsers { get; set; }
        public int TotalDepartments { get; set; }
        public int TotalRoles { get; set; }
        public int ActiveInternships { get; set; }

        // Table data
        public List<AdminUserRow> Users { get; set; } = new();
    }

    public class AdminUserRow
    {
        public int UserID { get; set; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string PrimaryRole { get; set; } = "";
        public string Departments { get; set; } = "";
    }
}
