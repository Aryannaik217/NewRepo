using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Intern_Managment.Models.Admin
{
    public class CreateUserViewModel
    {
        public CreateUserViewModel()
        {
            // Initialize collections so views and controller code can add/read without NREs
            AvailableRoles = new List<SelectListItem>();
            AvailableDepartments = new List<SelectListItem>();
            SelectedRoleIds = new List<int>();
            SelectedDepartmentIds = new List<int>();
            AvailableInternshipTypes = new List<SelectListItem>();

            // Initialize non-nullable string properties to safe defaults
            Username = string.Empty;
            Email = string.Empty;
            FirstName = string.Empty;
            LastName = string.Empty;
            PhoneNumber = string.Empty;
            Password = string.Empty;
            ConfirmPassword = string.Empty;
        }

        // Basic user fields
        [Required]
        [Display(Name = "Username")]
        public string Username { get; set; }

        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string Email { get; set; }

        [Display(Name = "First Name")]
        public string FirstName { get; set; }

        [Display(Name = "Last Name")]
        public string LastName { get; set; }

        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; }

        // Roles & Departments (checkboxes in view)
        public List<SelectListItem> AvailableRoles { get; set; }
        public List<int> SelectedRoleIds { get; set; }

        public List<SelectListItem> AvailableDepartments { get; set; }
        public List<int> SelectedDepartmentIds { get; set; }

        // Optional: internship type dropdown (controller may set)
        public List<SelectListItem> AvailableInternshipTypes { get; set; }

        // These are the fields controller expects for prefill / persist
        [Display(Name = "Internship Type")]
        public int? InternshipTypeID { get; set; }

        [Display(Name = "Start Date")]
        [DataType(DataType.Date)]
        public DateTime? StartDate { get; set; }

        [Display(Name = "End Date")]
        [DataType(DataType.Date)]
        public DateTime? EndDate { get; set; }

        // If invoked from ApprovedRequest -> CreateUser(requestId)
        public int? RequestId { get; set; }
    }
}
