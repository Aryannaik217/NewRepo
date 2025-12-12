namespace Intern_Managment.Models
{
    public class RoleSelectionViewModel
    {
        public string CurrentRole { get; set; } = string.Empty;

        public List<string> AvailableRoles { get; set; } = new List<string>();

        public string SelectedRole { get; set; } = string.Empty;
    }
}
