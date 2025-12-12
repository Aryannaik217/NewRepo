using Intern_Managment.Models.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace Intern_Managment.Controllers
{
    public class DashboardController : Controller
    {
        // NOTE:
        // In a real implementation you would inject repositories/services
        // and load data from the database using your ER diagram.
        // Here we just create empty models so the pages work and you can
        // wire up the data later.

        public IActionResult Admin()
        {
            var model = new AdminDashboardViewModel
            {
                TotalUsers = 0,
                ActiveRoles = 0,
                ActiveDepartments = 0,
                ActiveInterns = 0,
                RecentApprovals = new()
            };

            return View(model);
        }

        public IActionResult Hr()
        {
            var model = new HrDashboardViewModel
            {
                PendingRequests = 0,
                ApprovedNotJoined = 0,
                OngoingInternships = 0,
                EndingSoon = 0,
                PendingInternshipRequests = new()
            };

            return View(model);
        }

        public IActionResult DepartmentHead()
        {
            var model = new DepartmentHeadDashboardViewModel
            {
                TotalInternsInDepartment = 0,
                MentorsInDepartment = 0,
                InternshipsEndingSoon = 0,
                PendingEvaluations = 0,
                DepartmentInterns = new(),
                MentorLoads = new()
            };

            return View(model);
        }

        public IActionResult Mentor()
        {
            var model = new MentorDashboardViewModel
            {
                MyActiveInterns = 0,
                InternsEndingSoon = 0,
                PendingDocumentApprovals = 0,
                PendingFeedbacks = 0,
                MyInterns = new()
            };

            return View(model);
        }

        public IActionResult Intern()
        {
            var model = new InternDashboardViewModel
            {
                InternName = string.Empty,
                InternshipType = string.Empty,
                DepartmentName = string.Empty,
                MentorName = string.Empty,
                StartDate = string.Empty,
                EndDate = string.Empty,
                Status = string.Empty,
                Documents = new(),
                Approvals = new()
            };

            return View(model);
        }
    }
}
