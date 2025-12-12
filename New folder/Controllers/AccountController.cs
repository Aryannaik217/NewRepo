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
        private readonly IEncryptedRouteService _encryptedRoutes;

        public AccountController(
            IUserRepository userRepository,
            DapperContext context,
            IEncryptedRouteService encryptedRouteService)
        {
            _userRepository = userRepository;
            _context = context;
            _encryptedRoutes = encryptedRouteService;
        }

        // ---------------- Helpers ----------------

        private async Task<(int UserId, string Email, string FirstName, string LastName, byte[] Hash, byte[] Salt)?> GetUserByEmailAsync(string email)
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
            return roles.Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private string GetDefaultRole(List<string> roles)
        {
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

            return roles.FirstOrDefault() ?? string.Empty;
        }

        private void SetRoleSession(List<string> roles, string currentRole)
        {
            HttpContext.Session.SetString("CurrentRole", currentRole);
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

            return RedirectToAction("Index", "Home");
        }

        // ---------------- LOGIN / LOGOUT ----------------

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                var currentRole = HttpContext.Session.GetString("CurrentRole");
                if (!string.IsNullOrWhiteSpace(currentRole))
                    return RedirectToRoleDashboard(currentRole);

                // keep current behavior (redirect to select role)
                var selectPath = _encryptedRoutes?.GetPath("Account", "SelectRole");
                if (!string.IsNullOrWhiteSpace(selectPath))
                    return Redirect(selectPath);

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

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, $"{firstName} {lastName}".Trim()),
                new Claim(ClaimTypes.Email, email)
            };
            foreach (var r in roles) claims.Add(new Claim(ClaimTypes.Role, r));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                new AuthenticationProperties { IsPersistent = model.RememberMe, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });

            if (roles.Count == 1)
            {
                var singleRole = roles[0];
                SetRoleSession(roles, singleRole);
                return RedirectToRoleDashboard(singleRole);
            }

            var defaultRole = GetDefaultRole(roles);
            SetRoleSession(roles, defaultRole);

            var selectRolePath = _encryptedRoutes?.GetPath("Account", "SelectRole");
            if (!string.IsNullOrWhiteSpace(selectRolePath))
                return Redirect(selectRolePath);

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

        // ---------------- ROLE SELECT ----------------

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
            var roles = rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(r => r.Trim()).ToList();

            if (!roles.Any())
            {
                roles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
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

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SwitchRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role))
                return RedirectToRoleDashboard(HttpContext.Session.GetString("CurrentRole") ?? string.Empty);

            var rolesCsv = HttpContext.Session.GetString("AvailableRoles") ?? string.Empty;
            var roles = rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(r => r.Trim()).ToList();

            if (!roles.Any())
            {
                roles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }

            if (!roles.Contains(role, StringComparer.OrdinalIgnoreCase))
                return RedirectToAction("AccessDenied", "Account");

            SetRoleSession(roles, role);
            return RedirectToRoleDashboard(role);
        }

        // ---------------- CreateUser helper dropdowns ----------------

        private async Task LoadCreateUserDropdownsAsync(CreateUserViewModel vm)
        {
            using IDbConnection db = _context.CreateConnection();

            // Internship types - alias TypeName to Name
            var internshipTypes = await db.QueryAsync<(int Id, string Name)>(@"
        SELECT InternshipTypeID AS Id, TypeName AS Name
        FROM dbo.InternshipTypes
        WHERE IsActive = 1;
    ");

            vm.AvailableInternshipTypes = internshipTypes
                .Select(t => new SelectListItem { Value = t.Id.ToString(), Text = t.Name })
                .ToList();

            // Departments
            var departments = await db.QueryAsync<(int Id, string Name)>(@"
        SELECT DepartmentID AS Id, DepartmentName AS Name
        FROM dbo.Departments
        WHERE IsActive = 1;
    ");

            vm.AvailableDepartments = departments
                .Select(d => new SelectListItem { Value = d.Id.ToString(), Text = d.Name })
                .ToList();
        }


        // ---------------- CREATE USER (GET + POST) ----------------

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> CreateUser(int? requestId)
        {
            var model = new CreateUserViewModel();

            using IDbConnection db = _context.CreateConnection();

            if (requestId.HasValue)
            {
                var req = await db.QuerySingleOrDefaultAsync(@"
SELECT 
    r.CandidateName,
    r.CandidateEmail,
    r.CandidatePhone,
    r.DepartmentID,
    r.RequestedStartDate,
    r.RequestedEndDate,
    r.InternshipTypeID
FROM dbo.InternshipRequests r
WHERE r.RequestID = @RequestID
  AND r.CurrentStatus = 'Approved';",
                    new { RequestID = requestId.Value });

                if (req != null)
                {
                    // split into first/last
                    string fullName = (string)req.CandidateName ?? string.Empty;
                    var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length > 0) model.FirstName = parts[0];
                    if (parts.Length > 1) model.LastName = parts[1];

                    model.Email = req.CandidateEmail;
                    model.PhoneNumber = req.CandidatePhone;

                    if (!string.IsNullOrWhiteSpace(model.Email) && model.Email.Contains("@"))
                        model.Username = model.Email.Split('@')[0];

                    if (req.DepartmentID != null)
                        model.SelectedDepartmentIds = new List<int> { (int)req.DepartmentID };

                    // prefill start/end
                    if (req.RequestedStartDate != null)
                        model.StartDate = (DateTime?)req.RequestedStartDate;
                    if (req.RequestedEndDate != null)
                        model.EndDate = (DateTime?)req.RequestedEndDate;

                    // prefill internship type if present on request
                    if (req.InternshipTypeID != null)
                        model.InternshipTypeID = (int?)req.InternshipTypeID;

                    // pre-select Intern role by id if present
                    var internRoleId = await db.ExecuteScalarAsync<int?>(@"
SELECT RoleID FROM dbo.Roles WHERE LOWER(RoleName) = 'intern' AND IsActive = 1;");
                    if (internRoleId.HasValue)
                    {
                        model.SelectedRoleIds = new List<int> { internRoleId.Value };
                    }

                    model.RequestId = requestId.Value;
                }
            }

            await LoadCreateUserDropdownsAsync(model);
            return View(model);
        }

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

            // check duplicates
            var exists = await db.ExecuteScalarAsync<int>(@"
SELECT COUNT(*) FROM dbo.Users WHERE Email = @Email OR Username = @Username;",
                new { model.Email, model.Username });

            if (exists > 0)
            {
                ModelState.AddModelError(string.Empty, "A user with this email or username already exists.");
                await LoadCreateUserDropdownsAsync(model);
                return View(model);
            }

            // hash password
            byte[] passwordHash, passwordSalt;
            PasswordHelper.CreatePasswordHash(model.Password, out passwordHash, out passwordSalt);

            // insert user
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

            // ----- add roles -----
            if (model.SelectedRoleIds != null && model.SelectedRoleIds.Count > 0)
            {
                foreach (var roleId in model.SelectedRoleIds.Distinct())
                {
                    await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserRoles WHERE UserID = @UserID AND RoleID = @RoleID)
BEGIN
    INSERT INTO dbo.UserRoles (UserID, RoleID) VALUES (@UserID, @RoleID);
END;",
                        new { UserID = userId, RoleID = roleId });
                }
            }

            // get role ids we will need
            var roleLookupRows = await db.QueryAsync<(int RoleID, string RoleName)>(@"
SELECT RoleID, RoleName
FROM dbo.Roles
WHERE LOWER(RoleName) IN ('hr', 'mentor', 'departmenthead', 'intern') AND IsActive = 1;");
            var roleLookup = roleLookupRows.ToDictionary(x => x.RoleName.Trim().ToLower(), x => x.RoleID);

            roleLookup.TryGetValue("hr", out var hrRoleId);
            roleLookup.TryGetValue("mentor", out var mentorRoleId);
            roleLookup.TryGetValue("departmenthead", out var deptHeadRoleId);
            roleLookup.TryGetValue("intern", out var internRoleId);

            // ----- departments mapping for HR / Mentor / DepartmentHead -----
            if (model.SelectedDepartmentIds != null && model.SelectedDepartmentIds.Count > 0)
            {
                foreach (var deptId in model.SelectedDepartmentIds.Distinct())
                {
                    // HR
                    if (hrRoleId != 0 && model.SelectedRoleIds != null && model.SelectedRoleIds.Contains(hrRoleId))
                    {
                        await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserDepartments WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID) VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = hrRoleId });
                    }

                    // Mentor
                    if (mentorRoleId != 0 && model.SelectedRoleIds != null && model.SelectedRoleIds.Contains(mentorRoleId))
                    {
                        await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserDepartments WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID) VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = mentorRoleId });
                    }

                    // DepartmentHead → update Departments table AND add userdepartment
                    if (deptHeadRoleId != 0 && model.SelectedRoleIds != null && model.SelectedRoleIds.Contains(deptHeadRoleId))
                    {
                        await db.ExecuteAsync(@"
UPDATE dbo.Departments SET DepartmentHeadUserID = @UserID WHERE DepartmentID = @DeptID;",
                            new { UserID = userId, DeptID = deptId });

                        await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserDepartments WHERE UserID = @UserID AND DepartmentID = @DeptID AND RoleID = @RoleID)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID) VALUES (@UserID, @DeptID, @RoleID);
END;",
                            new { UserID = userId, DeptID = deptId, RoleID = deptHeadRoleId });
                    }
                }
            }

            // ----- Ensure interns are mapped to departments if they are interns (so department-head queries can pick them up) -----
            // Condition: if the created user has the Intern role (or the admin selected only Intern role)
            if (internRoleId != 0 && model.SelectedDepartmentIds != null && model.SelectedDepartmentIds.Count > 0 &&
                model.SelectedRoleIds != null && model.SelectedRoleIds.Contains(internRoleId))
            {
                foreach (var deptId in model.SelectedDepartmentIds.Distinct())
                {
                    await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserDepartments WHERE UserID = @UserID AND DepartmentID = @DeptID)
BEGIN
    INSERT INTO dbo.UserDepartments (UserID, DepartmentID, RoleID) VALUES (@UserID, @DeptID, @RoleID);
END;",
                        new { UserID = userId, DeptID = deptId, RoleID = internRoleId });
                }
            }

            // ----- If admin created an intern and provided start/end, insert into Interns -----
            // Note: your Interns table has NOT NULL columns; we need an InternshipTypeID. Prefer the model value
            // (prefilled from the request) else try to pick the incoming request's type, else fallback to first active type.
            if (internRoleId != 0 && model.SelectedRoleIds != null && model.SelectedRoleIds.Contains(internRoleId))
            {
                // only insert an Intern record if there is at least one department selected (department is required in your schema?)
                // and/or if you want interns stored even without a dept you can adapt this
                int internshipTypeIdToUse = 0;

                if (model.InternshipTypeID.HasValue)
                {
                    internshipTypeIdToUse = model.InternshipTypeID.Value;
                }
                else if (model.RequestId.HasValue)
                {
                    // try to read from the request again
                    var requestedType = await db.ExecuteScalarAsync<int?>(@"SELECT InternshipTypeID FROM dbo.InternshipRequests WHERE RequestID = @RequestID;",
                        new { RequestID = model.RequestId.Value });
                    if (requestedType.HasValue) internshipTypeIdToUse = requestedType.Value;
                }

                if (internshipTypeIdToUse == 0)
                {
                    // fallback: choose first active internship type (modify if you prefer a different default)
                    var firstType = await db.ExecuteScalarAsync<int?>(@"SELECT TOP 1 InternshipTypeID FROM dbo.InternshipTypes WHERE IsActive = 1 ORDER BY InternshipTypeID;");
                    internshipTypeIdToUse = firstType ?? 0;
                }

                // If still 0 and the column doesn't accept null, we must avoid inserting an invalid record.
                // We'll only insert into Interns if we have a valid internshipTypeIdToUse.
                if (internshipTypeIdToUse != 0)
                {
                    // For each department the intern belongs to, create an Intern record (if your app expects a single intern row, adapt to only insert once with primary dept)
                    // Here I will insert one Intern record per departmentId (so department-head queries can find interns by dept).
                    // If you only want a single record, change the loop to insert just once with the first dept.
                    var deptIdsForInternInsert = (model.SelectedDepartmentIds != null && model.SelectedDepartmentIds.Count > 0)
                        ? model.SelectedDepartmentIds.Distinct().ToList()
                        : new List<int> { 0 }; // if no dept selected we still could decide not to insert

                    foreach (var deptId in deptIdsForInternInsert)
                    {
                        // if deptId is 0 (no dept selected) skip insertion — adjust as needed for your schema
                        if (deptId == 0) continue;

                        await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.Interns
    WHERE UserID = @UserID AND DepartmentID = @DeptID AND InternshipTypeID = @InternshipTypeID
)
BEGIN
    INSERT INTO dbo.Interns 
    (
        UserID,
        InternshipTypeID,
        DepartmentID,
        MentorUserID,
        StartDate,
        EndDate,
        Status,
        GatePassID,
        DomainID,
        CreatedAt
    )
    VALUES
    (
        @UserID,
        @InternshipTypeID,
        @DeptID,
        NULL,
        @StartDate,
        @EndDate,
        @Status,
        NULL,
        NULL,
        SYSUTCDATETIME()
    );
END;",
                            new
                            {
                                UserID = userId,
                                InternshipTypeID = internshipTypeIdToUse,
                                DeptID = deptId,
                                StartDate = model.StartDate.HasValue ? (DateTime?)model.StartDate.Value.Date : null,
                                EndDate = model.EndDate.HasValue ? (DateTime?)model.EndDate.Value.Date : null,
                                Status = "Active"
                            });
                    }
                }
            }

            TempData["SuccessMessage"] = "User created successfully.";
            return RedirectToAction("Admin", "Dashboard");
        }
    }
}
