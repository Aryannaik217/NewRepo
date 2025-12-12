using Intern_Managment.Models.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace Intern_Managment.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Admin()
        {
            return View(new AdminDashboardViewModel());
        }

        public IActionResult Hr()
        {
            return View(new HrDashboardViewModel());
        }

        public IActionResult DepartmentHead()
        {
            return View(new DepartmentHeadDashboardViewModel());
        }

        public IActionResult Mentor()
        {
            return View(new MentorDashboardViewModel());
        }

        public IActionResult Intern()
        {
            return View(new InternDashboardViewModel());
        }
    }
}
