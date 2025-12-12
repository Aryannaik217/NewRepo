using Dapper;
using Intern_Management.Data;       // your DapperContext
using Intern_Managment.Models;      // viewmodels (InternRegistrationViewModel etc.)
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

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

        // -------------------------
        // small DTOs used internally
        // -------------------------
        private class InternshipRequestData
        {
            public int RequestID { get; set; }
            public string CandidateName { get; set; } = "";
            public string CandidateEmail { get; set; } = "";
            public string? CandidatePhone { get; set; }
            public string? CollegeName { get; set; }
            public int InternshipTypeID { get; set; }
            public int DepartmentID { get; set; }
            public DateTime? RequestedStartDate { get; set; }
            public DateTime? RequestedEndDate { get; set; }
            public string CurrentStatus { get; set; } = "";
            public int? InitiatorRoleID { get; set; }
            public int? InternID { get; set; }
        }

        private class UserBasic
        {
            public int UserID { get; set; }
            public string Email { get; set; } = "";
            public string FirstName { get; set; } = "";
            public string LastName { get; set; } = "";
            public string? PhoneNumber { get; set; }
        }

        // -------------------------
        // helpers: current user & role
        // -------------------------
        private int? CurrentUserId
        {
            get
            {
                var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(idStr, out var id)) return id;
                return null;
            }
        }

        private string? CurrentRole => HttpContext.Session.GetString("CurrentRole")?.Trim().ToLower();

        // -------------------------
        // check department authorization (DepartmentHead, HR, Mentor)
        // -------------------------
        private async Task<bool> IsUserAuthorizedForDepartmentAsync(
            IDbConnection db, int userId, string roleName, int departmentId)
        {
            roleName = roleName.ToLower();

            if (roleName == "departmenthead")
            {
                return await db.ExecuteScalarAsync<bool>(@"
                    SELECT CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END
                    FROM dbo.Departments
                    WHERE DepartmentID = @DeptID
                      AND DepartmentHeadUserID = @UserID",
                    new { DeptID = departmentId, UserID = userId });
            }
            else if (roleName == "hr" || roleName == "mentor")
            {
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

        // -------------------------
        // load dropdowns for Initiate page
        // -------------------------
        private async Task LoadDropdownsAsync(InternRegistrationViewModel vm)
        {
            using IDbConnection db = _context.CreateConnection();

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

            IEnumerable<(int, string)> deptRows;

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

        // -------------------------
        // GET: Initiate (show form)
        // -------------------------
        [HttpGet]
        public async Task<IActionResult> Initiate()
        {
            var vm = new InternRegistrationViewModel();
            await LoadDropdownsAsync(vm);
            return View(vm);
        }

        // -------------------------
        // POST: Initiate (create request)
        // -------------------------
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

            var authorized = await IsUserAuthorizedForDepartmentAsync(
                db, userId.Value, role, model.DepartmentID);

            if (!authorized)
            {
                ModelState.AddModelError("", "You are not authorized to create requests for this department.");
                await LoadDropdownsAsync(model);
                return View(model);
            }

            // initial status based on who initiated
            string initialStatus = role switch
            {
                "departmenthead" => "PendingHR",
                "hr" => "PendingDept",
                "mentor" => "PendingDept",
                _ => "PendingDept"
            };

            var initiatorRoleId = await db.ExecuteScalarAsync<int>(@"
                SELECT RoleID FROM dbo.Roles
                WHERE LOWER(RoleName) = @Role",
                new { Role = role });

            // Insert request — NOTE param names match column names RequestedStartDate/RequestedEndDate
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
                    RequestedStartDate = model.RequestedStartDate,
                    RequestedEndDate = model.RequestedEndDate,
                    Status = initialStatus,
                    UserID = userId.Value,
                    InitiatorRoleID = initiatorRoleId
                });

            // Log initial history row
            await db.ExecuteAsync(@"
INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, ActionDate)
VALUES
(@RequestID, @UserID, @RoleID, 'Initiated', SYSUTCDATETIME());",
                new { RequestID = requestId, UserID = userId.Value, RoleID = initiatorRoleId });

            // redirect user to their appropriate dashboard page
            return role switch
            {
                "departmenthead" => RedirectToAction("DepartmentHead", "Dashboard"),
                "hr" => RedirectToAction("Hr", "Dashboard"),
                "mentor" => RedirectToAction("Mentor", "Dashboard"),
                _ => RedirectToAction("Index", "Home")
            };
        }

        // -------------------------
        // POST: Approve (DepartmentHead / HR)
        // - DepartmentHead: moves request to PendingHR
        // - HR: final approval -> sets Approved (but DO NOT create intern user here)
        // -------------------------
        [Authorize(Roles = "DepartmentHead,HR")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            // logged-in user
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
                return RedirectToAction("Login", "Account");

            var currentRole = HttpContext.Session.GetString("CurrentRole")?.Trim();

            using IDbConnection db = _context.CreateConnection();

            var request = await db.QuerySingleOrDefaultAsync<InternshipRequestData>(@"
SELECT RequestID, DepartmentID, CurrentStatus, InternshipTypeID, CandidateEmail, RequestedStartDate, RequestedEndDate
FROM dbo.InternshipRequests
WHERE RequestID = @Id;",
                new { Id = id });

            if (request == null)
                return NotFound();

            var deptId = request.DepartmentID;

            // DepartmentHead approval
            if (string.Equals(currentRole, "DepartmentHead", StringComparison.OrdinalIgnoreCase))
            {
                // verify dept head
                var isDeptHead = await db.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM dbo.Departments
                    WHERE DepartmentID = @DeptID AND DepartmentHeadUserID = @UserID;",
                    new { DeptID = deptId, UserID = userId });

                if (isDeptHead == 0)
                    return RedirectToAction("AccessDenied", "Account");

                await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET CurrentStatus = 'PendingHR'
WHERE RequestID = @Id;

INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, ActionDate)
VALUES
(@Id, @UserID, (SELECT RoleID FROM dbo.Roles WHERE RoleName = 'DepartmentHead'), 'Approved', SYSUTCDATETIME());",
                    new { Id = id, UserID = userId });

                return RedirectToAction("DepartmentHeadApprovals", "Dashboard");
            }

            // HR approval — final approval step, but do NOT create user here.
            if (string.Equals(currentRole, "HR", StringComparison.OrdinalIgnoreCase))
            {
                // verify HR for dept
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

                // Set Approved status — but do NOT create User/Intern yet.
                await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET CurrentStatus = 'Approved'
WHERE RequestID = @Id;

INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, ActionDate)
VALUES
(@Id, @UserID, (SELECT RoleID FROM dbo.Roles WHERE RoleName = 'HR'), 'Approved', SYSUTCDATETIME());",
                    new { Id = id, UserID = userId });

                // HR should be redirected to HR page
                return RedirectToAction("Hr", "Dashboard");
            }

            // otherwise no access
            return RedirectToAction("AccessDenied", "Account");
        }

        // -------------------------
        // POST: Reject
        // -------------------------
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
SELECT RequestID, DepartmentID FROM dbo.InternshipRequests WHERE RequestID = @RequestID;",
                new { RequestID = id });

            if (request == null)
                return NotFound();

            var allowed = await IsUserAuthorizedForDepartmentAsync(db, userId.Value, role, request.DepartmentID);
            if (!allowed)
                return RedirectToAction("AccessDenied", "Account");

            await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET CurrentStatus = 'Rejected'
WHERE RequestID = @RequestID;",
                new { RequestID = request.RequestID });

            var approverRoleId = await db.ExecuteScalarAsync<int>(@"
                SELECT RoleID FROM dbo.Roles WHERE LOWER(RoleName) = @RoleName;",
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

            return role == "departmenthead"
                ? RedirectToAction("DepartmentHeadApprovals", "Dashboard")
                : RedirectToAction("Hr", "Dashboard");
        }

        // -------------------------
        // Admin action: create user & finalize intern creation from an Approved request
        // This is the action the admin will click (Create User) from the Approved list.
        // -------------------------
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUserFromRequest(int requestId, string? password = null)
        {
            // password optional; if null admin UI can show a create-user screen to choose password
            using IDbConnection db = _context.CreateConnection();

            var request = await db.QuerySingleOrDefaultAsync<InternshipRequestData>(@"
SELECT
    r.RequestID,
    r.CandidateName,
    r.CandidateEmail,
    r.CandidatePhone,
    r.CollegeName,
    r.InternshipTypeID,
    r.DepartmentID,
    r.RequestedStartDate,
    r.RequestedEndDate,
    r.CurrentStatus,
    r.InternID
FROM dbo.InternshipRequests r
WHERE r.RequestID = @RequestID;",
                new { RequestID = requestId });

            if (request == null)
                return NotFound();

            if (!string.Equals(request.CurrentStatus, "Approved", StringComparison.OrdinalIgnoreCase))
            {
                // admin should only create user for Approved requests
                TempData["ErrorMessage"] = "Request must be in Approved state to create user.";
                return RedirectToAction("ApprovedRequests", "Dashboard");
            }

            // Perform the same finalize flow that creates user + intern and updates InternshipRequests.InternID.
            // We open the connection and start a transaction inside FinalizeInternCreationAsync.
            try
            {
                await FinalizeInternCreationAsync(db, request, adminPassword: password);
            }
            catch (Exception ex)
            {
                // log / show friendly message
                TempData["ErrorMessage"] = "Failed to create user/intern: " + ex.Message;
                return RedirectToAction("ApprovedRequests", "Dashboard");
            }

            TempData["SuccessMessage"] = "User and Intern created successfully.";
            return RedirectToAction("ApprovedRequests", "Dashboard");
        }

        // -------------------------
        // Safe delete for approved/pending requests (used in dashboard delete button)
        // Deletes request + approval history. Uses a transaction to avoid FK issues.
        // -------------------------
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteApprovedRequest(int id)
        {
            using IDbConnection db = _context.CreateConnection();
            db.Open(); // ensure open for transaction
            using var tran = db.BeginTransaction();

            try
            {
                // delete history first to avoid FK constraints
                await db.ExecuteAsync("DELETE FROM dbo.RequestApprovalHistory WHERE RequestID = @Id", new { Id = id }, tran);
                await db.ExecuteAsync("DELETE FROM dbo.InternshipRequests WHERE RequestID = @Id", new { Id = id }, tran);

                tran.Commit();
                TempData["SuccessMessage"] = "Request deleted.";
                return RedirectToAction("ApprovedRequests", "Dashboard");
            }
            catch (Exception ex)
            {
                tran.Rollback();
                TempData["ErrorMessage"] = "Delete failed: " + ex.Message;
                return RedirectToAction("ApprovedRequests", "Dashboard");
            }
        }

        // -------------------------
        // transactional finalization (create user, assign intern role, create Intern row and link into request)
        // This method is called by Admin CreateUserFromRequest.
        // IMPORTANT: we ensure the connection is open and do all DB ops inside a single transaction.
        // -------------------------
        private async Task FinalizeInternCreationAsync(IDbConnection db, InternshipRequestData request, string? adminPassword = null)
        {
            // ensure connection open (BeginTransaction requires an open connection)
            if (db.State != ConnectionState.Open) db.Open();

            using var tran = db.BeginTransaction();

            // 1) ensure a user exists for this email
            var user = await db.QuerySingleOrDefaultAsync<UserBasic>(@"
SELECT TOP 1 UserID, Email, FirstName, LastName, PhoneNumber
FROM dbo.Users
WHERE Email = @Email;",
                new { Email = request.CandidateEmail }, tran);

            int userId;

            if (user == null)
            {
                // create new user with password provided by admin OR default (if adminPassword null)
                var passwordToUse = string.IsNullOrWhiteSpace(adminPassword) ? "Intern@123" : adminPassword;

                using var hmac = new HMACSHA512();
                var passwordSalt = hmac.Key;
                var passwordHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(passwordToUse));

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
                var username = atIndex > 0 ? request.CandidateEmail.Substring(0, atIndex) : request.CandidateEmail;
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
                    }, tran);
            }
            else
            {
                userId = user.UserID;
            }

            // 2) ensure user has Intern role
            var internRoleId = await db.ExecuteScalarAsync<int>(@"
SELECT RoleID FROM dbo.Roles WHERE RoleName = 'Intern';", transaction: tran);

            await db.ExecuteAsync(@"
IF NOT EXISTS (SELECT 1 FROM dbo.UserRoles WHERE UserID = @UserID AND RoleID = @RoleID)
BEGIN
    INSERT INTO dbo.UserRoles (UserID, RoleID) VALUES (@UserID, @RoleID);
END;",
                new { UserID = userId, RoleID = internRoleId }, tran);

            // 3) create Intern row (link to user)
            int internId = await db.ExecuteScalarAsync<int>(@"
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
                }, tran);

            // 4) update request to link InternID and keep status as Approved (or 'Completed')
            await db.ExecuteAsync(@"
UPDATE dbo.InternshipRequests
SET InternID = @InternID, CurrentStatus = 'Completed'
WHERE RequestID = @RequestID;",
                new { InternID = internId, RequestID = request.RequestID }, tran);

            // 5) log history
            var adminRoleId = await db.ExecuteScalarAsync<int>(@"
SELECT RoleID FROM dbo.Roles WHERE LOWER(RoleName) = 'admin';", transaction: tran);

            await db.ExecuteAsync(@"
INSERT INTO dbo.RequestApprovalHistory
(RequestID, ActionTakenByID, RoleID, ActionTaken, ActionDate)
VALUES
(@RequestID, @UserID, @RoleID, 'UserCreated', SYSUTCDATETIME());",
                new { RequestID = request.RequestID, UserID = CurrentUserId ?? 0, RoleID = adminRoleId }, tran);

            tran.Commit();
        }
    }
}
