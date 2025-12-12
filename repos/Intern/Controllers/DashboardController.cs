using Dapper;
using Intern_Management.Data;
using Intern_Managment.Models.Dashboard;
using Intern_Managment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Intern_Managment.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        // dependencies (readonly and initialized in single ctor)
        private readonly DapperContext _context;
        private readonly IEncryptedRouteService _enc;

        // single constructor that receives all required services
        public DashboardController(DapperContext context, IEncryptedRouteService enc)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _enc = enc ?? throw new ArgumentNullException(nameof(enc));
        }

        //------------------------------------------------------------------
        // Helpers
        //------------------------------------------------------------------

        private int? CurrentUserId
        {
            get
            {
                var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(idStr, out var id)) return id;
                return null;
            }
        }

        private string? CurrentRole =>
            HttpContext.Session.GetString("CurrentRole")?.Trim();

        private bool HasRole(string requiredRole)
        {
            var role = CurrentRole;
            return !string.IsNullOrWhiteSpace(role) &&
                   role.Equals(requiredRole, StringComparison.OrdinalIgnoreCase);
        }

        //------------------------------------------------------------------
        // ADMIN DASHBOARD (COUNTS ONLY)
        //------------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Admin()
        {
            using IDbConnection db = _context.CreateConnection();

            var vm = new AdminDashboardViewModel();

            // Dashboard counts
            vm.TotalUsers = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Users");

            vm.TotalDepartments = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Departments WHERE IsActive = 1");

            vm.TotalRoles = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Roles");

            vm.ActiveInternships = await db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*)
                FROM dbo.InternshipRequests
                WHERE CurrentStatus = 'Approved'
            ");

            // Example: expose encrypted links to the view
            ViewBag.SelectRole = _enc.GetPath("Account", "SelectRole");
            ViewBag.UserListUrl = _enc.GetPath("Admin", "Userlist");
            ViewBag.ApprovedReqUrl = _enc.GetPath("Admin", "ApprovedRequests");
            ViewBag.CreateUserUrl = _enc.GetPath("Account", "CreateUser");
            ViewBag.DepartmentHeadApprovals = _enc.GetPath("Dashboard", "DepartmentHeadApprovals");
            ViewBag.DepartmentHeadLastYearInterns = _enc.GetPath("Dashboard", "DepartmentHeadLastYearInterns");
            ViewBag.InternshipInitiate = _enc.GetPath("Internship", "Initiate");

            return View(vm);
        }

        //------------------------------------------------------------------
        // ADMIN – USER LIST PAGE
        //------------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UserList()
        {
            using IDbConnection db = _context.CreateConnection();

            var userRows = await db.QueryAsync<AdminUserRow>(@"
SELECT 
    u.UserID,
    (u.FirstName + ' ' + u.LastName) AS FullName,
    u.Email,
    r.RoleName AS PrimaryRole,
    ISNULL(STUFF((
        SELECT ', ' + d.DepartmentName
        FROM dbo.UserDepartments ud
        JOIN dbo.Departments d ON ud.DepartmentID = d.DepartmentID
        WHERE ud.UserID = u.UserID
        FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, ''),'None') AS Departments
FROM dbo.Users u
LEFT JOIN dbo.UserRoles ur ON u.UserID = ur.UserID
LEFT JOIN dbo.Roles r ON ur.RoleID = r.RoleID
ORDER BY u.UserID ASC;
");

            var list = userRows.ToList();

            return View(list);
        }

        //------------------------------------------------------------------
        // ADMIN – APPROVED INTERNSHIP REQUESTS (PENDING USER CREATION)
        //------------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ApprovedRequests()
        {
            using IDbConnection db = _context.CreateConnection();

            var requests = await db.QueryAsync<ApprovedRequestRow>(@"
                SELECT
                    r.RequestID,
                    r.CandidateName,
                    r.CandidateEmail,
                    r.CandidatePhone,
                    d.DepartmentName,
                    it.TypeName       AS InternshipType,
                    r.RequestedStartDate,
                    r.RequestedEndDate,
                    r.CreatedAt
                FROM dbo.InternshipRequests r
                INNER JOIN dbo.Departments d
                    ON r.DepartmentID = d.DepartmentID
                INNER JOIN dbo.InternshipTypes it
                    ON r.InternshipTypeID = it.InternshipTypeID
                WHERE r.CurrentStatus = 'Approved'
                  AND r.InternID IS NULL
                ORDER BY r.CreatedAt DESC;
            ");

            return View(requests);
        }

        //------------------------------------------------------------------
        // Delete Approved internship requests
        //------------------------------------------------------------------
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteApproved(int id)
        {
            using IDbConnection db = _context.CreateConnection();
            db.Open();
            using var tx = db.BeginTransaction();

            try
            {
                await db.ExecuteAsync(@"
                    DELETE FROM dbo.RequestApprovalHistory
                    WHERE RequestID = @ID;
                ", new { ID = id }, tx);

                var rows = await db.ExecuteAsync(@"
                    DELETE FROM dbo.InternshipRequests
                    WHERE RequestID = @ID
                      AND CurrentStatus = 'Approved'
                      AND InternID IS NULL;
                ", new { ID = id }, tx);

                tx.Commit();

                if (rows > 0) TempData["SuccessMessage"] = "Approved request deleted.";
                else TempData["WarningMessage"] = "Request not deleted — it may no longer be 'Approved' or an intern was already created.";

                return RedirectToAction("ApprovedRequests", "Dashboard");
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                TempData["ErrorMessage"] = "Error deleting approved request: " + ex.Message;
                return RedirectToAction("ApprovedRequests", "Dashboard");
            }
            finally
            {
                db.Close();
            }
        }

        //------------------------------------------------------------------
        // HR DASHBOARD
        //------------------------------------------------------------------
        [Authorize(Roles = "HR")]
        public async Task<IActionResult> Hr()
        {
            if (!HasRole("HR"))
                return RedirectToAction("AccessDenied", "Account");

            var userId = CurrentUserId;
            if (userId == null)
                return RedirectToAction("Login", "Account");

            var vm = new HrDashboardViewModel();

            using IDbConnection db = _context.CreateConnection();

            var deptIds = (await db.QueryAsync<int>(@"
                SELECT ud.DepartmentID
                FROM dbo.UserDepartments ud
                INNER JOIN dbo.Roles r ON ud.RoleID = r.RoleID
                WHERE ud.UserID = @UserID
                  AND r.RoleName = 'HR';",
                new { UserID = userId.Value }
            )).ToList();

            if (!deptIds.Any())
            {
                vm.PendingRequests = new List<HrPendingRequestRow>();
                vm.PendingRequestsCount = 0;
                vm.ApprovedNotJoinedCount = 0;
                vm.OngoingInternshipsCount = 0;
                vm.EndingSoonCount = 0;
                return View(vm);
            }

            var pendingList = (await db.QueryAsync<HrPendingRequestRow>(@"
                SELECT
                    r.RequestID,
                    r.CandidateName,
                    r.CandidateEmail,
                    d.DepartmentName,
                    it.TypeName       AS InternshipType,
                    r.RequestedStartDate,
                    r.RequestedEndDate,
                    r.CreatedAt,
                    r.CurrentStatus
                FROM dbo.InternshipRequests r
                INNER JOIN dbo.Departments d
                    ON r.DepartmentID = d.DepartmentID
                INNER JOIN dbo.InternshipTypes it
                    ON r.InternshipTypeID = it.InternshipTypeID
                WHERE r.CurrentStatus = 'PendingHR'
                  AND r.DepartmentID IN @DeptIDs
                ORDER BY r.CreatedAt DESC;",
                new { DeptIDs = deptIds })).ToList();

            vm.PendingRequests = pendingList;
            vm.PendingRequestsCount = pendingList.Count;

            vm.ApprovedNotJoinedCount = await db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*)
                FROM dbo.Interns i
                WHERE i.Status = 'Active'
                  AND i.StartDate > CAST(SYSUTCDATETIME() AS DATE);");

            vm.OngoingInternshipsCount = await db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*)
                FROM dbo.Interns i
                WHERE i.Status = 'Active'
                  AND ISNULL(i.StartDate, CAST(SYSUTCDATETIME() AS DATE)) <= CAST(SYSUTCDATETIME() AS DATE)
                  AND ISNULL(i.EndDate,   CAST(SYSUTCDATETIME() AS DATE)) >= CAST(SYSUTCDATETIME() AS DATE);");

            vm.EndingSoonCount = await db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*)
                FROM dbo.Interns i
                WHERE i.Status = 'Active'
                  AND i.EndDate BETWEEN CAST(SYSUTCDATETIME() AS DATE)
                                   AND DATEADD(DAY, 30, CAST(SYSUTCDATETIME() AS DATE));");

            return View(vm);
        }

        //------------------------------------------------------------------
        // DEPARTMENT HEAD DASHBOARD
        //------------------------------------------------------------------
        [Authorize(Roles = "DepartmentHead")]
        public IActionResult DepartmentHead()
        {
            if (!HasRole("DepartmentHead"))
                return RedirectToAction("AccessDenied", "Account");

            var vm = new DepartmentHeadDashboardViewModel();
            return View(vm);
        }

        //------------------------------------------------------------------
        // DEPT HEAD – Pending approvals list
        //------------------------------------------------------------------
        [Authorize(Roles = "DepartmentHead")]
        public async Task<IActionResult> DepartmentHeadApprovals()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
                return RedirectToAction("Login", "Account");

            using IDbConnection db = _context.CreateConnection();

            var deptIds = (await db.QueryAsync<int>(@"
                SELECT DepartmentID
                FROM dbo.Departments
                WHERE DepartmentHeadUserID = @UserID;",
                new { UserID = userId }
            )).ToList();

            if (!deptIds.Any())
            {
                ViewBag.Message = "No departments are assigned to you as Department Head.";
                return View(new List<dynamic>());
            }

            var requests = await db.QueryAsync(@"
                SELECT
                    r.RequestID,
                    r.CandidateName,
                    r.CandidateEmail,
                    d.DepartmentName,
                    it.TypeName AS InternshipType,
                    r.RequestedStartDate,
                    r.RequestedEndDate,
                    r.CurrentStatus,
                    r.CreatedAt
                FROM dbo.InternshipRequests r
                INNER JOIN dbo.Departments d ON r.DepartmentID = d.DepartmentID
                INNER JOIN dbo.InternshipTypes it ON r.InternshipTypeID = it.InternshipTypeID
                WHERE r.CurrentStatus = 'PendingDept'
                  AND r.DepartmentID IN @DeptIDs
                ORDER BY r.CreatedAt DESC;",
                new { DeptIDs = deptIds });

            return View(requests);
        }

        //------------------------------------------------------------------
        // DEPT HEAD – Interns in last year
        //------------------------------------------------------------------
        [Authorize(Roles = "DepartmentHead")]
        public async Task<IActionResult> DepartmentHeadInternsLastYear()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
                return RedirectToAction("Login", "Account");

            using IDbConnection db = _context.CreateConnection();

            var deptIds = (await db.QueryAsync<int>(@"
                SELECT DepartmentID
                FROM dbo.Departments
                WHERE DepartmentHeadUserID = @UserID;",
                new { UserID = userId }
            )).ToList();

            if (!deptIds.Any())
            {
                ViewBag.Message = "No departments are assigned to you as Department Head.";
                return View(new List<dynamic>());
            }

            var today = DateTime.UtcNow.Date;
            var oneYearAgo = today.AddYears(-1);

            var interns = await db.QueryAsync(@"
                SELECT
                    i.InternID,
                    u.FirstName + ' ' + u.LastName AS InternName,
                    u.Email,
                    u.PhoneNumber,
                    d.DepartmentName,
                    it.TypeName AS InternshipType,
                    i.StartDate,
                    i.EndDate,
                    i.Status
                FROM dbo.Interns i
                INNER JOIN dbo.Users u ON i.UserID = u.UserID
                INNER JOIN dbo.Departments d ON i.DepartmentID = d.DepartmentID
                INNER JOIN dbo.InternshipTypes it ON i.InternshipTypeID = it.InternshipTypeID
                WHERE i.DepartmentID IN @DeptIDs
                  AND i.StartDate <= @Today
                  AND ISNULL(i.EndDate, @Today) >= @OneYearAgo
                ORDER BY i.StartDate DESC;",
                new { DeptIDs = deptIds, Today = today, OneYearAgo = oneYearAgo });

            return View(interns);
        }

        //------------------------------------------------------------------
        // HR – separate approvals page (optional, uses same list as dashboard)
        //------------------------------------------------------------------
        [Authorize(Roles = "HR")]
        public async Task<IActionResult> HrApprovals()
        {
            var userId = CurrentUserId;
            if (userId == null)
                return RedirectToAction("Login", "Account");

            using IDbConnection db = _context.CreateConnection();

            var deptIds = (await db.QueryAsync<int>(@"
                SELECT ud.DepartmentID
                FROM dbo.UserDepartments ud
                INNER JOIN dbo.Roles r ON ud.RoleID = r.RoleID
                WHERE ud.UserID = @UserID
                  AND r.RoleName = 'HR';",
                new { UserID = userId.Value }
            )).ToList();

            if (!deptIds.Any())
            {
                ViewBag.Message = "No departments are assigned to you as HR.";
                return View(new List<HrPendingRequestRow>());
            }

            var pendingList = await db.QueryAsync<HrPendingRequestRow>(@"
                SELECT
                    r.RequestID,
                    r.CandidateName,
                    r.CandidateEmail,
                    d.DepartmentName,
                    it.TypeName AS InternshipType,
                    r.RequestedStartDate,
                    r.RequestedEndDate,
                    r.CreatedAt,
                    r.CurrentStatus
                FROM dbo.InternshipRequests r
                INNER JOIN dbo.Departments d ON r.DepartmentID = d.DepartmentID
                INNER JOIN dbo.InternshipTypes it ON r.InternshipTypeID = it.InternshipTypeID
                WHERE r.CurrentStatus = 'PendingHR'
                  AND r.DepartmentID IN @DeptIDs
                ORDER BY r.CreatedAt DESC;",
                new { DeptIDs = deptIds });

            return View(pendingList);
        }

        //------------------------------------------------------------------
        // MENTOR & INTERN DASHBOARDS
        //------------------------------------------------------------------
        [Authorize(Roles = "Mentor")]
        public IActionResult Mentor()
        {
            if (!HasRole("Mentor"))
                return RedirectToAction("AccessDenied", "Account");

            var vm = new MentorDashboardViewModel();
            return View(vm);
        }

        [Authorize(Roles = "Intern")]
        public IActionResult Intern()
        {
            if (!HasRole("Intern"))
                return RedirectToAction("AccessDenied", "Account");

            var vm = new InternDashboardViewModel();
            return View(vm);
        }
    }
}
