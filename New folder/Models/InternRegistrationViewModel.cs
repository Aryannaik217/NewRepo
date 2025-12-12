using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Intern_Managment.Models
{
    public class InternRegistrationViewModel
    {
        [Required]
        [Display(Name = "Candidate Name")]
        public string CandidateName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [Display(Name = "Candidate Email")]
        public string CandidateEmail { get; set; } = string.Empty;

        [Display(Name = "Candidate Phone")]
        public string? CandidatePhone { get; set; }

        [Display(Name = "College Name")]
        public string? CollegeName { get; set; }

        [Required]
        [Display(Name = "Internship Type")]
        public int InternshipTypeID { get; set; }

        [Required]
        [Display(Name = "Department")]
        public int DepartmentID { get; set; }

        [Display(Name = "Requested Start Date")]
        [DataType(DataType.Date)]
        public DateTime? RequestedStartDate { get; set; }

        [Display(Name = "Requested End Date")]
        [DataType(DataType.Date)]
        public DateTime? RequestedEndDate { get; set; }

        public IEnumerable<SelectListItem>? InternshipTypes { get; set; }
        public IEnumerable<SelectListItem>? Departments { get; set; }
    }
}
