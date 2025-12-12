using Dapper;
using Intern_Managment.Models;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Intern_Managment.Data
{
    public class UserRepository
    {
        private readonly string _connectionString;

        public UserRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            const string sql = @"
                SELECT UserId, Name, Email, PasswordHash, IsActive
                FROM Users
                WHERE Email = @Email AND IsActive = 1;";

            return await db.QueryFirstOrDefaultAsync<User>(sql, new { Email = email });
        }

        public async Task<List<string>> GetUserRolesAsync(int userId)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            const string sql = @"
                SELECT Role
                FROM UserRoles
                WHERE UserId = @UserId;";

            var roles = await db.QueryAsync<string>(sql, new { UserId = userId });
            return roles.ToList();
        }
    }
}
