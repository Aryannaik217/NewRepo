using Dapper;
using Intern_Management.Data;
using Intern_Managment.Data;
using Intern_Managment.Helpers;
using Intern_Managment.Models;
using Intern_Managment.Models.Admin;
using Intern_Managment.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Intern_Managment.Controllers
{
    public class AccountController : Controller
    {
        private readonly IUserRepository _userRepository;
        private readonly DapperContext _context;
        private readonly IEncryptedRouteService _encryptedRouteService;

        public AccountController(
            IUserRepository userRepository,
            DapperContext context,
            IEncryptedRouteService encryptedRouteService)
        {
            _userRepository = userRepository;
            _context = context;
            _encryptedRouteService = encryptedRouteService;
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

        private async Task<(int UserId, string Email, string FirstName, string LastName, byte[] Hash, byte[] Salt)?>
            GetUserByEmailAsync(string email)
        {
            using IDbConnection db = _context.CreateConnection();

            const string sql = @"
SELECT TOP 1
    UserID       AS UserId,
    Email,
    FirstName,
    LastName,
    PasswordHash AS Hash,
    PasswordSalt AS Salt
FROM dbo.Users
WHERE Email = @Email
  AND IsActive = 1;";

            var result = await db.QueryFirstOrDefaultAsync<(int, string, string, string, byte[], byte[])?>(sql, new { Email = email });

            return result;
        }

        private async Task<List<string>> GetUserRolesAsync(int userId)
        {
            using IDbConnection db = _context.CreateConnection();

            const string sql = @"
SELECT r.RoleName
FROM dbo.UserRoles ur
INNER JOIN dbo.Roles r ON ur.RoleID = r.RoleID
WHERE ur.UserID = @UserID
  AND r.IsActive = 1;";

            var roles = await db.QueryAsync<string>(sql, new { UserID = userId });
            return roles.Select(r => r.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
        }

        private string GetDefaultRole(List<string> roles)
        {
            // Priority order if user has multiple roles
            string[] priority =
            {
                "Admin",
                "HR",
                "DepartmentHead",
                "Mentor",
                "Intern"
            };

            foreach (var p in priority)
            {
                if (roles.Any(r => r.Equals(p, StringComparison.OrdinalIgnoreCase)))
                    return p;
            }

            // Fallback: first role, or empty string
            return roles.FirstOrDefault() ?? string.Empty;
        }

        private void SetRoleSession(List<string> roles, string currentRole)
        {
            HttpContext.Session.SetString("CurrentRole", currentRole);

            // Store available roles as comma-separated string for dropdown
            var rolesCsv = string.Join(",", roles);
            HttpContext.Session.SetString("AvailableRoles", rolesCsv);
        }

        private IActionResult RedirectToRoleDashboard(string role)
        {
            role = role?.Trim() ?? string.Empty;

            if (role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("Admin", "Dashboard");

            if (role.Equals("HR", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("Hr", "Dashboard");

            if (role.Equals("DepartmentHead", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("DepartmentHead", "Dashboard");

            if (role.Equals("Mentor", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("Mentor", "Dashboard");

            if (role.Equals("Intern", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("Intern", "Dashboard");

            // If no role, just go home
            return RedirectToAction("Index", "Home");
        }

        // --------------------------------------------------------------------
        // LOGIN / LOGOUT
        // --------------------------------------------------------------------

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            // If already authenticated, either go to current role or ask them to pick role
            if (User?.Identity?.IsAuthenticated == true)
            {
                var currentRole = HttpContext.Session.GetString("CurrentRole");
                if (!string.IsNullOrWhiteSpace(currentRole))
                {
                    return RedirectToRoleDashboard(currentRole);
                }

                // Logged in but no CurrentRole in session → go to role selection
                return RedirectToAction("SelectRole", "Account");
            }

            return View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userRecord = await GetUserByEmailAsync(model.Email);
            if (userRecord == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var (userId, email, firstName, lastName, hash, salt) = userRecord.Value;

            // Verify password
            if (!PasswordHelper.VerifyPasswordHash(model.Password, hash, salt))
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var roles = await GetUserRolesAsync(userId);
            if (!roles.Any())
            {
                ModelState.AddModelError(string.Empty, "No roles are assigned to this user. Please contact Admin.");
                return View(model);
            }

            // Build claims (include all roles)
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, $"{firstName} {lastName}".Trim()),
                new Claim(ClaimTypes.Email, email)
            };

            foreach (var r in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, r));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                });

            // If user has ONLY ONE role -> go straight to that dashboard
            if (roles.Count == 1)
            {
                var singleRole = roles[0];
                SetRoleSession(roles, singleRole);
                return RedirectToRoleDashboard(singleRole);
            }

            // MULTIPLE ROLES -> send to role selection screen
            var defaultRole = GetDefaultRole(roles);   // e.g. Admin if exists
            SetRoleSession(roles, defaultRole);       // keep all roles in session
            return RedirectToAction("SelectRole", "Account");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Account");
        }

        // --------------------------------------------------------------------
        // ACCESS DENIED
        // --------------------------------------------------------------------

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // --------------------------------------------------------------------
        // ROLE SELECTION / SWITCH ROLE
        // --------------------------------------------------------------------

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> SelectRole()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
                return RedirectToAction("Login", "Account");

            var roles = await GetUserRolesAsync(userId);
            var currentRole = HttpContext.Session.GetString("CurrentRole") ?? GetDefaultRole(roles);

            var model = new RoleSelectionViewModel
            {
                CurrentRole = currentRole,
                AvailableRoles = roles
            };

            return View(model);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SelectRole(RoleSelectionViewModel model)
        {
            var rolesCsv = HttpContext.Session.GetString("AvailableRoles") ?? string.Empty;
            var roles = rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                .Select(r => r.Trim())
                                .ToList();

            if (!roles.Any())
            {
                // Fallback: read claims
                roles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            if (!roles.Any())
                return RedirectToAction("Login", "Account");

            if (!roles.Contains(model.SelectedRole, StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "You are not assigned to this role.");
                model.AvailableRoles = roles;
                return View(model);
            }

            SetRoleSession(roles, model.SelectedRole);
            return RedirectToRoleDashboard(model.SelectedRole);
        }

        // Used by navbar dropdown to switch roles quickly.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SwitchRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role))
                return RedirectToRoleDashboard(HttpContext.Session.GetString("CurrentRole") ?? string.Empty);

            var rolesCsv = HttpContext.Session.GetString("AvailableRoles") ?? string.Empty;
            var roles = rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                .Select(r => r.Trim())
                                .ToList();

            if (!roles.Any())
            {
                roles = User.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            if (!roles.Contains(role, StringComparer.OrdinalIgnoreCase))
                return RedirectToAction("AccessDenied", "Account");

            SetRoleSession(roles, role);
            return RedirectToRoleDashboard(role);
        }

        // --------------------------------------------------------------------
        // ADMIN: CREATE USER
        // --------------------------------------------------------------------

        // -------------------------------------------------------------
        // CREATE USER – helper to load dropdowns
        // -------------------------------------------------------------
        private async Task LoadCreateUserDropdownsAsync(CreateUserViewModel vm)
        {
            using IDbConnection db = _context.CreateConnection();

            // ----- Roles -----
            var roles = await db.QueryAsync<(int RoleID, string RoleName)>(@"
        SELECT RoleID, RoleName
        FROM dbo.Roles
        WHERE IsActive = 1;
    ");

            vm.AvailableRoles = new List<SelectListItem>();
            foreach (var r in roles)
            {
                vm.AvailableRoles.Add(new SelectListItem
                {
                    Value = r.RoleID.ToString(),
                    Text = r.RoleName
                });
            }

            // ----- Departments -----
            var depts = await db.QueryAsync<(int DepartmentID, string DepartmentName)>(@"
        SELECT DepartmentID, DepartmentName
        FROM dbo.Departments
        WHERE IsActive = 1;
    ");

            vm.AvailableDepartments = new List<SelectListItem>();
            foreach (var d in depts)
            {
                vm.AvailableDepartments.Add(new SelectListItem
                {
                    Value = d.DepartmentID.ToString(),
                    Text = d.DepartmentName
                });
            }
        }

        // -------------------------------------------------------------
        // CREATE USER (GET) – supports optional requestId for pre-fill
        // -------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> CreateUser(int? requestId)
        {
            var model = new CreateUserViewModel();

            // If we came from Approved Requests, prefill from InternshipRequests
            if (requestId.HasValue)
            {
                using IDbConnection db = _context.CreateConnection();

                var req = await db.QuerySingleOrDefaultAsync(@"
            SELECT 
                r.CandidateName,
                r.CandidateEmail,
                r.CandidatePhone,
                r.DepartmentID
            FROM dbo.InternshipRequests r
            WHERE r.RequestID = @RequestID
              AND r.CurrentStatus = 'Approved';",
                    new { RequestID = requestId.Value });

                if (req != null)
                {
                    // Split CandidateName into First / Last (simple split on first space)
                    string fullName = (string)req.CandidateName ?? string.Empty;
                    var parts = fullName.Trim()
                                        .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

                    if (parts.Length > 0)
                        model.FirstName = parts[0];
                    if (parts.Length > 1)
                        model.LastName = parts[1];

                    model.Email = req.CandidateEmail;
                    model.PhoneNumber = req.CandidatePhone;

                    // Suggest username as the part before '@'
                    if (!string.IsNullOrWhiteSpace(model.Email) &&
                        model.Email.Contains("@"))
                    {
                        model.Username = model.Email.Split('@')[0];
                    }

                    // Pre-select department
                    model.SelectedDepartmentIds = new List<int> { (int)req.DepartmentID };

                    // Pre-select Intern role if it exists
                    var internRoleId = await db.ExecuteScalarAsync<int?>(@"
                SELECT RoleID 
                FROM dbo.Roles 
                WHERE RoleName = 'Intern';");

                    if (internRoleId.HasValue)
                    {
                        model.SelectedRoleIds = new List<int> { internRoleId.Value };
                    }
                }
            }

            // Always load dropdowns last so Available* are populated
            await LoadCreateUserDropdownsAsync(model);
            return View(model);
        }

        // -------------------------------------------------------------
        // CREATE USER (POST) – unchanged, just using helper above
        // -------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(CreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await LoadCreateUserDropdownsAsync(model);
                return View(model);
            }

            using IDbConnection db = _context.CreateConnection();

            // Check duplicate email/username
            var exists = await db.ExecuteScalarAsync<int>(@"
        SELECT COUNT(*)
        FROM dbo.Users
        WHERE Email = @Email OR Username = @Username;",
                new { model.Email, model.Username });

            if (exists > 0)
            {
                ModelState.AddModelError(string.Empty,
                    "A user with this email or username already exists.");
                await LoadCreateUserDropdownsAsync(model);
                return View(model);
            }

            // Hash password
            byte[] passwordHash, passwordSalt;
            PasswordHelper.CreatePasswordHash(model.Password, out passwordHash, out passwordSalt);

            // Insert user
            var userId = await db.ExecuteScalarAsync<int>(@"
INSERT INTO dbo.Users
(
    Username,
    Email,
    PasswordHash,
    PasswordSalt,
    FirstName,
    LastName,
    PhoneNumber
)
VALUES
(
    @Username,
    @Email,
    @PasswordHash,
    @PasswordSalt,
    @FirstName,
    @LastName,
    @PhoneNumber
);

SELECT CAST(SCOPE_IDENTITY() AS INT);",
                new
                {
                    model.Username,
                    model.Email,
                    PasswordHash = passwordHash,
                    PasswordSalt = passwordSalt,
                    model.FirstName,
                    model.LastName,
                    model.PhoneNumber
                });

            // Add roles
            if (model.SelectedRoleIds != null && model.SelectedRoleIds.Count > 0)
            {
                foreach (var roleId in model.SelectedRoleIds.Distinct())
                {
                    await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.UserRoles
    WHERE UserID = @UserID AND RoleID = @RoleID
)
BEGIN
    INSERT INTO dbo.UserRoles (UserID, RoleID)
    VALUES (@UserID, @RoleID);
END;",
                        new { UserID = userId, RoleID = roleId });
                }
            }

            // Department mappings for HR / Mentor / DepartmentHead
            if (model.SelectedDepartmentIds != null && model.SelectedDepartmentIds.Count > 0)
            {
                var roleLookup = (await db.QueryAsync<(int RoleID, string RoleName)>(@"
            SELECT RoleID, RoleName
            FROM dbo.Roles
            WHERE LOWER(RoleName) IN ('hr', 'mentor', 'departmenthead');"))
                    .ToDictionary(x => x.RoleName.Trim().ToLower(), x => x.RoleID);

                roleLookup.TryGetValue("hr", out var hrRoleId);
                roleLookup.TryGetValue("mentor", out var mentorRoleId);
                roleLookup.TryGetValue("departmenthead", out var deptHeadRoleId);

                foreach (var deptId in model.SelectedDepartmentIds.Distinct())
                {
                    // HR → UserDepartments
                    if (hrRoleId != 0 &&
                        model.SelectedRoleIds != null &&
                        model.SelectedRoleIds.Contains(hrRoleId))
                    {
                        await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.UserDepartments
    WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID
)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID)
    VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = hrRoleId });
                    }

                    // Mentor → UserDepartments
                    if (mentorRoleId != 0 &&
                        model.SelectedRoleIds != null &&
                        model.SelectedRoleIds.Contains(mentorRoleId))
                    {
                        await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.UserDepartments
    WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID
)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID)
    VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = mentorRoleId });
                    }

                    // DepartmentHead → update Departments AND add to UserDepartments
                    if (deptHeadRoleId != 0 &&
                        model.SelectedRoleIds != null &&
                        model.SelectedRoleIds.Contains(deptHeadRoleId))
                    {
                        await db.ExecuteAsync(@"
UPDATE dbo.Departments
SET DepartmentHeadUserID = @UserID
WHERE DepartmentID = @DeptID;",
                            new { UserID = userId, DeptID = deptId });

                        await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.UserDepartments
    WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID
)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID)
    VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = deptHeadRoleId });
                    }
                }
            }

            TempData["SuccessMessage"] = "User created successfully.";
            return RedirectToAction("Admin", "Dashboard");
        }


    }
}
