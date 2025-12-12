using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Intern_Managment.Models.Admin
{
    public class CreateUserViewModel
    {
        [Required]
        [Display(Name = "Username")]
        public string Username { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [Display(Name = "First Name")]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Last Name")]
        public string LastName { get; set; } = string.Empty;

        [Display(Name = "Phone Number")]
        public string? PhoneNumber { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [MinLength(6)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // 🔹 NEW FIELD: Used when creating a user from Approved Internship Request
        public int? OriginRequestID { get; set; }

        // Roles
        public List<SelectListItem> AvailableRoles { get; set; } = new();
        public List<int> SelectedRoleIds { get; set; } = new();

        // Departments (used for HR / Mentor / DepartmentHead)
        public List<SelectListItem> AvailableDepartments { get; set; } = new();
        public List<int> SelectedDepartmentIds { get; set; } = new();
    }
}
