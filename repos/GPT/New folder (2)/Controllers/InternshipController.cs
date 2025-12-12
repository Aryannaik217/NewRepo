using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Dapper;
using Intern_Management.Data;
using Intern_Managment.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Intern_Managment.Controllers
{
    [Authorize]
    public class InternshipController : Controller
    {
        private readonly DapperContext _context;

        public InternshipController(DapperContext context)
        {
            _context = context;
        }

        //--------------------------------------------------------------------
        // Helpers: current user + current role
        //--------------------------------------------------------------------

        private int? CurrentUserId
        {
            get
            {
                var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(idStr, out var id)) return id;
                return null;
            }
        }

        // stored as lower-case in session helper
        private string? CurrentRole =>
            HttpContext.Session.GetString("CurrentRole")?.Trim().ToLower();

        //--------------------------------------------------------------------
        // Small DTOs used internally
        //--------------------------------------------------------------------

        private class InternshipRequestData
        {
            public int RequestID { get; set; }
            public string CandidateName { get; set; } = "";
            public string CandidateEmail { get; set; } = "";
            public string? CandidatePhone { get; set; }
            public string? CollegeName { get; set; }
            public int DepartmentID { get; set; }
            public int InternshipTypeID { get; set; }
            public DateTime? RequestedStartDate { get; set; }
            public DateTime? RequestedEndDate { get; set; }
            public string CurrentStatus { get; set; } = "";
            public int? InitiatorRoleID { get; set; }
            public int? InternID { get; set; }

            public int? DepartmentHeadUserID { get; set; }
            public string? InitiatorRoleName { get; set; }
        }

        private class UserBasic
        {
            public int UserID { get; set; }
            public string Email { get; set; } = "";
            public string FirstName { get; set; } = "";
            public string LastName { get; set; } = "";
            public string? PhoneNumber { get; set; }
        }

        //--------------------------------------------------------------------
        // Department authorization helper
        //--------------------------------------------------------------------

        private async Task<bool> IsUserAuthorizedForDepartmentAsync(
            IDbConnection db, int userId, string roleName, int departmentId)
        {
            roleName = roleName.ToLower();

            if (roleName == "departmenthead")
            {
                // DepartmentHeadUserID column
                return await db.ExecuteScalarAsync<bool>(@"
                    SELECT CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END
                    FROM dbo.Departments
                    WHERE DepartmentID = @DeptID
                      AND DepartmentHeadUserID = @UserID",
                    new { DeptID = departmentId, UserID = userId });
            }
            else if (roleName == "hr" || roleName == "mentor")
            {
                // UserDepartments mapping table
                return await db.ExecuteScalarAsync<bool>(@"
                    SELECT CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END
                    FROM dbo.UserDepartments ud
                    INNER JOIN dbo.Roles r ON ud.RoleID = r.RoleID
                    WHERE ud.UserID = @UserID
                      AND ud.DepartmentID = @DeptID
                      AND LOWER(r.RoleName) = @RoleName",
                    new { UserID = userId, DeptID = departmentId, RoleName = roleName });
            }

            return false;
        }

        //--------------------------------------------------------------------
        // Load dropdown values (intern types & departments)
        //--------------------------------------------------------------------

        private async Task LoadDropdownsAsync(InternRegistrationViewModel vm)
        {
            using IDbConnection db = _context.CreateConnection();

            // Internship types
            var types = await db.QueryAsync<(int Id, string Name)>(@"
                SELECT InternshipTypeID AS Id, TypeName AS Name
                FROM dbo.InternshipTypes
                WHERE IsActive = 1");

            vm.InternshipTypes = types.Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = t.Name
            });

            var userId = CurrentUserId;
            var role = CurrentRole;

            if (userId == null || role == null)
            {
                vm.Departments = Enumerable.Empty<SelectListItem>();
                return;
            }

            IEnumerable<(int Id, string Name)> deptRows;

            if (role == "departmenthead")
            {
                deptRows = await db.QueryAsync<(int, string)>(@"
                    SELECT DepartmentID, DepartmentName
                    FROM dbo.Departments
                    WHERE IsActive = 1 AND DepartmentHeadUserID = @UserID",
                    new { UserID = userId.Value });
            }
            else if (role == "hr" || role == "mentor")
            {
                deptRows = await db.QueryAsync<(int, string)>(@"
                    SELECT d.DepartmentID, d.DepartmentName
                    FROM dbo.UserDepartments ud
                    JOIN dbo.Departments d ON ud.DepartmentID = d.DepartmentID
                    JOIN dbo.Roles r ON ud.RoleID = r.RoleID
                    WHERE ud.UserID = @UserID AND LOWER(r.RoleName) = @RoleName
                      AND d.IsActive = 1",
                    new { UserID = userId.Value, RoleName = role });
            }
            else
            {
                deptRows = Enumerable.Empty<(int, string)>();
            }

            vm.Departments = deptRows.Select(d => new SelectListItem
            {
                Value = d.Item1.ToString(),
                Text = d.Item2
            });
        }

        //--------------------------------------------------------------------
        // GET: Initiate
        //--------------------------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Initiate()
        {
            var vm = new InternRegistrationViewModel();
            await LoadDropdownsAsync(vm);
            return View(vm);
        }

        //--------------------------------------------------------------------
        // POST: Initiate
        //--------------------------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Initiate(InternRegistrationViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await LoadDropdownsAsync(model);
                return View(model);
            }

            var userId = CurrentUserId;
            var role = CurrentRole;
            if (userId == null || role == null)
                return RedirectToAction("Login", "Account");

            using IDbConnection db = _context.CreateConnection();

            // Check department authorization
            var allowed = await IsUserAuthorizedForDepartmentAsync(
                db, userId.Value, role, model.DepartmentID);

            if (!allowed)
            {
                ModelState.AddModelError("", "You cannot create interns for this department.");
                await LoadDropdownsAsync(model);
                return View(model);
            }

            // Role → initial status
            string initialStatus = role switch
            {
                "departmenthead" => "PendingHR",   // DH -> only HR approves
                "hr" => "PendingDept", // HR -> only DH approves
                "mentor" => "PendingDept", // Mentor -> DH then HR
                _ => "PendingDept"
            };

            // Get role ID
            var initiatorRoleId = await db.ExecuteScalarAsync<int>(@"
                SELECT RoleID FROM dbo.Roles
                WHERE LOWER(RoleName) = @Role",
                new { Role = role });

            // Insert request
            var requestId = await db.ExecuteScalarAsync<int>(@"
INSERT INTO dbo.InternshipRequests
(
    CandidateName,
    CandidateEmail,
    CandidatePhone,
    CollegeName,
    InternshipTypeID,
    DepartmentID,
    RequestedStartDate,
    RequestedEndDate,
    CurrentStatus,
    CreatedAt,
    CreatedByUserID,
    InitiatorRoleID
)
VALUES
(
    @CandidateName,
    @CandidateEmail,
    @CandidatePhone,
    @CollegeName,
    @InternshipTypeID,
    @DepartmentID,
    @RequestedStartDate,
    @RequestedEndDate,
    @Status,
    SYSUTCDATETIME(),
    @UserID,
    @InitiatorRoleID
);

SELECT CAST(SCOPE_IDENTITY() AS INT);",
                new
                {
                    model.CandidateName,
                    model.CandidateEmail,
                    model.CandidatePhone,
                    model.CollegeName,
                    model.InternshipTypeID,
                    model.DepartmentID,
                    model.RequestedStartDate,
                    model.RequestedEndDate,
                    Status = initialStatus,
                    UserID = userId.Value,
                    InitiatorRoleID = initiatorRoleId
                });

            // Log history
            await db.ExecuteAsync(@"
INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, ActionDate)
VALUES
(@RequestID, @UserID, @RoleID, 'Initiated', SYSUTCDATETIME());",
                new { RequestID = requestId, UserID = userId.Value, RoleID = initiatorRoleId });

            // Redirect based on role
            return role switch
            {
                "departmenthead" => RedirectToAction("DepartmentHead", "Dashboard"),
                "hr" => RedirectToAction("Hr", "Dashboard"),
                "mentor" => RedirectToAction("Mentor", "Dashboard"),
                _ => RedirectToAction("Index", "Home")
            };
        }

        //--------------------------------------------------------------------
        // POST: Approve
        //--------------------------------------------------------------------

        [Authorize(Roles = "DepartmentHead,HR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            // Logged-in user
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
                return RedirectToAction("Login", "Account");

            var currentRole = HttpContext.Session.GetString("CurrentRole")?.Trim();

            using (IDbConnection db = _context.CreateConnection())
            {
                // 1) Load the request
                var request = await db.QuerySingleOrDefaultAsync<dynamic>(
                    @"SELECT RequestID, DepartmentID, CurrentStatus
              FROM dbo.InternshipRequests
              WHERE RequestID = @Id;",
                    new { Id = id });

                if (request == null)
                    return NotFound();

                int deptId = (int)request.DepartmentID;

                // 2) Branch based on current role

                // ---------- DEPARTMENT HEAD APPROVAL ----------
                if (string.Equals(currentRole, "DepartmentHead", StringComparison.OrdinalIgnoreCase))
                {
                    // Check that this user is the DepartmentHead of that department
                    var isDeptHead = await db.ExecuteScalarAsync<int>(
                        @"SELECT COUNT(*)
                  FROM dbo.Departments
                  WHERE DepartmentID = @DeptID
                    AND DepartmentHeadUserID = @UserID;",
                        new { DeptID = deptId, UserID = userId });

                    if (isDeptHead == 0)
                        return RedirectToAction("AccessDenied", "Account");

                    // Dept Head: move to PendingHR
                    await db.ExecuteAsync(@"
                UPDATE dbo.InternshipRequests
                SET CurrentStatus = 'PendingHR'
                WHERE RequestID = @Id;

                INSERT INTO dbo.RequestApprovalHistory
                    (RequestID, ActionTakenByID, RoleID, ActionTaken, Comments, ActionDate)
                VALUES
                    (@Id,
                     @UserID,
                     (SELECT RoleID FROM dbo.Roles WHERE RoleName = 'DepartmentHead'),
                     'Approved',
                     NULL,
                     SYSUTCDATETIME());
            ", new { Id = id, UserID = userId });

                    return RedirectToAction("DepartmentHeadApprovals", "Dashboard");
                }

                // ---------- HR APPROVAL ----------
                if (string.Equals(currentRole, "HR", StringComparison.OrdinalIgnoreCase))
                {
                    // Check that this user is HR for that department
                    var isHrForDept = await db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*)
                FROM dbo.UserDepartments ud
                JOIN dbo.Roles r ON ud.RoleID = r.RoleID
                WHERE ud.UserID = @UserID
                  AND ud.DepartmentID = @DeptID
                  AND r.RoleName = 'HR';",
                        new { UserID = userId, DeptID = deptId });

                    if (isHrForDept == 0)
                        return RedirectToAction("AccessDenied", "Account");

                    // HR: final approval -> Approved
                    await db.ExecuteAsync(@"
                UPDATE dbo.InternshipRequests
                SET CurrentStatus = 'Approved'
                WHERE RequestID = @Id;

                INSERT INTO dbo.RequestApprovalHistory
                    (RequestID, ActionTakenByID, RoleID, ActionTaken, Comments, ActionDate)
                VALUES
                    (@Id,
                     @UserID,
                     (SELECT RoleID FROM dbo.Roles WHERE RoleName = 'HR'),
                     'Approved',
                     NULL,
                     SYSUTCDATETIME());
            ", new { Id = id, UserID = userId });

                    return RedirectToAction("Hr", "Dashboard");
                }
            }

            // Any other role → no access
            return RedirectToAction("AccessDenied", "Account");
        }


        //--------------------------------------------------------------------
        // POST: Reject
        //--------------------------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? comments)
        {
            var userId = CurrentUserId;
            var role = CurrentRole;

            if (userId == null || role == null)
                return RedirectToAction("Login", "Account");

            if (role != "departmenthead" && role != "hr")
                return RedirectToAction("AccessDenied", "Account");

            using IDbConnection db = _context.CreateConnection();

            var request = await db.QuerySingleOrDefaultAsync<InternshipRequestData>(@"
SELECT
    r.RequestID,
    r.DepartmentID,
    r.CurrentStatus
FROM dbo.InternshipRequests r
WHERE r.RequestID = @RequestID;",
                new { RequestID = id });

            if (request == null)
                return NotFound();

            var allowed = await IsUserAuthorizedForDepartmentAsync(
                db, userId.Value, role, request.DepartmentID);

            if (!allowed)
                return RedirectToAction("AccessDenied", "Account");

            await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET CurrentStatus = 'Rejected'
WHERE RequestID = @RequestID;",
                new { RequestID = request.RequestID });

            var approverRoleId = await db.ExecuteScalarAsync<int>(@"
                SELECT RoleID
                FROM dbo.Roles
                WHERE LOWER(RoleName) = @RoleName;",
                new { RoleName = role });

            await db.ExecuteAsync(@"
INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, Comments, ActionDate)
VALUES
(@RequestID, @UserID, @RoleID, 'Rejected', @Comments, SYSUTCDATETIME());",
                new
                {
                    RequestID = request.RequestID,
                    UserID = userId.Value,
                    RoleID = approverRoleId,
                    Comments = comments
                });

            if (role == "departmenthead")
                return RedirectToAction("DepartmentHeadApprovals", "Dashboard");

            if (role == "hr")
                return RedirectToAction("Hr", "Dashboard");

            return RedirectToAction("Index", "Home");
        }

        //--------------------------------------------------------------------
        // Final intern creation after last approval
        //--------------------------------------------------------------------

        private async Task FinalizeInternCreationAsync(IDbConnection db, InternshipRequestData request)
        {
            using var tran = db.BeginTransaction();

            // 1. Ensure a User exists for this email
            var user = await db.QuerySingleOrDefaultAsync<UserBasic>(@"
SELECT TOP 1 UserID, Email, FirstName, LastName, PhoneNumber
FROM dbo.Users
WHERE Email = @Email;",
                new { Email = request.CandidateEmail }, tran);

            int userId;

            if (user == null)
            {
                // create new user with default password
                const string defaultPassword = "Intern@123";

                using var hmac = new HMACSHA512();
                var passwordSalt = hmac.Key;
                var passwordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(defaultPassword));

                string firstName = request.CandidateName;
                string lastName = "";
                if (!string.IsNullOrWhiteSpace(request.CandidateName))
                {
                    var parts = request.CandidateName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    firstName = parts[0];
                    if (parts.Length > 1)
                        lastName = string.Join(' ', parts.Skip(1));
                }

                var atIndex = request.CandidateEmail.IndexOf('@');
                var username = atIndex > 0
                    ? request.CandidateEmail.Substring(0, atIndex)
                    : request.CandidateEmail;

                username += "_" + Guid.NewGuid().ToString("N").Substring(0, 4);

                userId = await db.ExecuteScalarAsync<int>(@"
INSERT INTO dbo.Users
(
    Username,
    Email,
    PasswordHash,
    PasswordSalt,
    FirstName,
    LastName,
    PhoneNumber,
    IsActive,
    CreatedAt
)
VALUES
(
    @Username,
    @Email,
    @PasswordHash,
    @PasswordSalt,
    @FirstName,
    @LastName,
    @PhoneNumber,
    1,
    SYSUTCDATETIME()
);

SELECT CAST(SCOPE_IDENTITY() AS INT);",
                    new
                    {
                        Username = username,
                        Email = request.CandidateEmail,
                        PasswordHash = passwordHash,
                        PasswordSalt = passwordSalt,
                        FirstName = firstName,
                        LastName = lastName,
                        PhoneNumber = request.CandidatePhone
                    },
                    tran);
            }
            else
            {
                userId = user.UserID;
            }

            // 2. Ensure user has Intern role
            var internRoleId = await db.ExecuteScalarAsync<int>(@"
SELECT RoleID
FROM dbo.Roles
WHERE RoleName = 'Intern';", transaction: tran);

            await db.ExecuteAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM dbo.UserRoles
    WHERE UserID = @UserID AND RoleID = @RoleID
)
BEGIN
    INSERT INTO dbo.UserRoles (UserID, RoleID)
    VALUES (@UserID, @RoleID);
END;",
                new { UserID = userId, RoleID = internRoleId }, tran);

            // 3. Create Intern row (if not already linked)
            int internId = request.InternID ?? await db.ExecuteScalarAsync<int>(@"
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
    @DepartmentID,
    NULL,
    @StartDate,
    @EndDate,
    'Active',
    NULL,
    NULL,
    SYSUTCDATETIME()
);

SELECT CAST(SCOPE_IDENTITY() AS INT);",
                new
                {
                    UserID = userId,
                    InternshipTypeID = request.InternshipTypeID,
                    DepartmentID = request.DepartmentID,
                    StartDate = request.RequestedStartDate,
                    EndDate = request.RequestedEndDate
                },
                tran);

            // 4. Update request as Approved + link InternID
            await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET CurrentStatus = 'Approved',
    InternID = @InternID
WHERE RequestID = @RequestID;",
                new { InternID = internId, RequestID = request.RequestID },
                tran);

            tran.Commit();
        }
    }
}
