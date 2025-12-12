using Intern_Managment.Data;
using Intern_Managment.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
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

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userRepository.GetUserByEmailAsync(model.Email);

            // Simple password check for now (plain text).
            // Replace with hashing logic later.
            if (user == null || user.PasswordHash != model.Password)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return View(model);
            }

            TempData["UserId"] = user.UserId;
            TempData["UserName"] = user.Name ?? string.Empty;

            return RedirectToAction("SelectRole");
        }

        // GET: /Account/SelectRole
        [HttpGet]
        public async Task<IActionResult> SelectRole()
        {
            // Safely read user id from TempData
            if (!(TempData["UserId"] is int userId))
                return RedirectToAction("Login");

            var roles = await _userRepository.GetUserRolesAsync(userId);

            var model = new RoleSelectionViewModel
            {
                Roles = roles ?? new List<string>()
            };

            // Keep TempData values for the POST request
            TempData.Keep("UserId");
            TempData.Keep("UserName");

            return View(model);
        }

        // POST: /Account/SelectRole
        [HttpPost]
        public IActionResult SelectRole(RoleSelectionViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Roles ??= new List<string>();
                return View(model);
            }

            // Here you would create auth cookie / claims etc.

            switch (model.SelectedRole.ToLower())
            {
                case "admin":
                case "hr":
                    return RedirectToAction("Index", "Home"); // change to your admin dashboard if needed

                case "mentor":
                    return RedirectToAction("Index", "Home"); // change as needed

                case "intern":
                    return RedirectToAction("Index", "Home"); // change as needed

                default:
                    ModelState.AddModelError(string.Empty, "Role not recognized.");
                    model.Roles ??= new List<string>();
                    return View(model);
            }
        }
    }
}
