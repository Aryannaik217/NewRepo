using Intern_Managment.Data;
using Intern_Managment.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Intern_Managment.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserRepository _userRepository;

        public AccountController(UserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        // ========== LOGIN ==========

        [HttpGet]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // Get user by email
            var user = await _userRepository.GetUserByEmailAsync(model.Email);

            // NOTE: Replace this with proper hashing & verification in production
            if (user == null || user.PasswordHash != model.Password)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "User is inactive.");
                return View(model);
            }

            // Save UserId in session
            HttpContext.Session.SetInt32("UserId", user.UserId);

            // Get all roles for this user
            var roles = await _userRepository.GetUserRolesAsync(user.UserId); // List<string>

            if (roles == null || roles.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "No roles assigned to this user.");
                return View(model);
            }

            // Save roles in session so we can switch later
            HttpContext.Session.SetString("AvailableRoles", string.Join(",", roles));

            if (roles.Count == 1)
            {
                // Only one role → directly set current role & go to dashboard
                var role = roles[0];
                HttpContext.Session.SetString("CurrentRole", role);
                return RedirectToRoleDashboard(role);
            }
            else
            {
                // Multiple roles → go to SelectRole page
                var vm = new RoleSelectionViewModel
                {
                    Roles = roles
                };
                return View("SelectRole", vm);
            }
        }

        // ========== SELECT ROLE (PAGE) ==========

        [HttpGet]
        public IActionResult SelectRole()
        {
            var rolesString = HttpContext.Session.GetString("AvailableRoles");
            if (string.IsNullOrEmpty(rolesString))
            {
                // No roles in session → force login
                return RedirectToAction("Login");
            }

            var roles = rolesString.Split(',').Select(r => r.Trim()).ToList();

            var vm = new RoleSelectionViewModel
            {
                Roles = roles
            };

            return View(vm);
        }

        [HttpPost]
        public IActionResult SelectRole(RoleSelectionViewModel model)
        {
            var rolesString = HttpContext.Session.GetString("AvailableRoles");
            if (string.IsNullOrEmpty(rolesString))
            {
                return RedirectToAction("Login");
            }

            var roles = rolesString.Split(',').Select(r => r.Trim()).ToList();

            if (!ModelState.IsValid || !roles.Contains(model.SelectedRole))
            {
                ModelState.AddModelError(string.Empty, "Please select a valid role.");
                model.Roles = roles;
                return View(model);
            }

            // Save chosen role as current
            HttpContext.Session.SetString("CurrentRole", model.SelectedRole);

            // Redirect to correct dashboard
            return RedirectToRoleDashboard(model.SelectedRole);
        }

        // ========== CHANGE ROLE FROM DROPDOWN ==========

        [HttpPost]
        public IActionResult ChangeRole(string selectedRole)
        {
            var rolesString = HttpContext.Session.GetString("AvailableRoles");
            if (string.IsNullOrEmpty(rolesString))
            {
                // No roles in session → ask user to login again
                return RedirectToAction("Login");
            }

            var roles = rolesString.Split(',').Select(r => r.Trim()).ToList();

            // Validate
            if (string.IsNullOrEmpty(selectedRole) || !roles.Contains(selectedRole))
            {
                // Invalid role – send user to full SelectRole page
                return RedirectToAction("SelectRole");
            }

            // Save chosen role as current
            HttpContext.Session.SetString("CurrentRole", selectedRole);

            // Redirect to that role's dashboard
            return RedirectToRoleDashboard(selectedRole);
        }

        // Optional endpoint to open the SelectRole page manually
        [HttpGet]
        public IActionResult SwitchRole()
        {
            return RedirectToAction("SelectRole");
        }

        // ========== HELPER: REDIRECT BY ROLE ==========

        private IActionResult RedirectToRoleDashboard(string role)
        {
            if (string.IsNullOrWhiteSpace(role))
                return RedirectToAction("Index", "Home");

            switch (role.Trim().ToLower())
            {
                case "admin":
                    return RedirectToAction("Admin", "Dashboard");

                case "hr":
                case "human resources":
                    return RedirectToAction("Hr", "Dashboard");

                case "department head":
                case "department_head":
                case "depthead":
                case "hod":
                    return RedirectToAction("DepartmentHead", "Dashboard");

                case "mentor":
                    return RedirectToAction("Mentor", "Dashboard");

                case "intern":
                    return RedirectToAction("Intern", "Dashboard");

                default:
                    return RedirectToAction("Index", "Home");
            }
        }
    }
}
