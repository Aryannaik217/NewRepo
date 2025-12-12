using Dapper;
using Intern_Managment.Models;
using Intern_Management.Data;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Intern_Managment.Data
{
    public class UserRepository : IUserRepository
    {
        private readonly DapperContext _context;

        public UserRepository(DapperContext context)
        {
            _context = context;
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            using IDbConnection db = _context.CreateConnection();

            const string sql = @"
                SELECT TOP 1 
                    UserID,
                    Username,
                    Email,
                    PasswordHash,
                    PasswordSalt,
                    FirstName,
                    LastName,
                    PhoneNumber,
                    IsActive,
                    CreatedAt
                FROM dbo.Users
                WHERE Email = @Email AND IsActive = 1;";

            return await db.QueryFirstOrDefaultAsync<User>(sql, new { Email = email });
        }

        public async Task<IEnumerable<dynamic>> GetRolesAsync()
        {
            using var connection = _context.CreateConnection();

            var sql = @"
                SELECT
                    RoleID,
                    RoleName
                FROM dbo.Roles
                WHERE IsActive = 1
                ORDER BY RoleName;";

            // Dapper returns IEnumerable<dynamic> here
            return await connection.QueryAsync(sql);
        }

        public async Task<IEnumerable<dynamic>> GetDepartmentsAsync()
        {
            using var connection = _context.CreateConnection();

            var sql = @"
                SELECT
                    DepartmentID,
                    DepartmentName
                FROM dbo.Departments
                WHERE IsActive = 1
                ORDER BY DepartmentName;";

            return await connection.QueryAsync(sql);
        }

        public async Task<List<string>> GetUserRolesAsync(int userId)
        {
            using IDbConnection db = _context.CreateConnection();

            const string sql = @"
                SELECT r.RoleName
                FROM dbo.UserRoles ur
                INNER JOIN dbo.Roles r ON ur.RoleID = r.RoleID
                WHERE ur.UserID = @UserID;";

            var roles = await db.QueryAsync<string>(sql, new { UserID = userId });
            return roles.ToList();
        }
    }
}
