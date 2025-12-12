using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Intern_Managment.Models
{
    public class RoleSelectionViewModel
    {
        [Required]
        public string SelectedRole { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = new List<string>();
    }
}
