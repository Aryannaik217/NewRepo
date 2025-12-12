using Intern_Managment.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Intern_Managment.Data
{
    public interface IUserRepository
    {
        Task<User?> GetUserByEmailAsync(string email);
        
        Task<List<string>> GetUserRolesAsync(int userId);

        Task<IEnumerable<dynamic>> GetRolesAsync();

        Task<IEnumerable<dynamic>> GetDepartmentsAsync();

    }
}
