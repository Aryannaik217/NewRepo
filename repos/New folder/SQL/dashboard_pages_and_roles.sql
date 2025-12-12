-- Example SQL script for inserting dashboard pages and mapping them to roles.
-- Adjust table and column names to match your actual schema.

-- PAGES
INSERT INTO Pages (PageKey, PageName, PagePath, IsActive)
VALUES
('ADMIN_DASHBOARD',        'Admin Dashboard',           '/Dashboard/Admin',          1),
('HR_DASHBOARD',           'HR Dashboard',              '/Dashboard/Hr',             1),
('DEPT_HEAD_DASHBOARD',    'Department Head Dashboard', '/Dashboard/DepartmentHead', 1),
('MENTOR_DASHBOARD',       'Mentor Dashboard',          '/Dashboard/Mentor',         1),
('INTERN_DASHBOARD',       'Intern Dashboard',          '/Dashboard/Intern',         1);

-- ROLEPAGES
-- Assuming you have a Roles table with RoleId and RoleName like: Admin, HR, Department Head, Mentor, Intern

INSERT INTO RolePages (RoleId, PageId, CanView, CanEdit)
SELECT r.RoleId, p.PageId, 1, 0
FROM Roles r
JOIN Pages p ON p.PageKey = 'ADMIN_DASHBOARD'
WHERE r.RoleName = 'Admin';

INSERT INTO RolePages (RoleId, PageId, CanView, CanEdit)
SELECT r.RoleId, p.PageId, 1, 0
FROM Roles r
JOIN Pages p ON p.PageKey = 'HR_DASHBOARD'
WHERE r.RoleName = 'HR';

INSERT INTO RolePages (RoleId, PageId, CanView, CanEdit)
SELECT r.RoleId, p.PageId, 1, 0
FROM Roles r
JOIN Pages p ON p.PageKey = 'DEPT_HEAD_DASHBOARD'
WHERE r.RoleName IN ('Department Head', 'HOD');

INSERT INTO RolePages (RoleId, PageId, CanView, CanEdit)
SELECT r.RoleId, p.PageId, 1, 0
FROM Roles r
JOIN Pages p ON p.PageKey = 'MENTOR_DASHBOARD'
WHERE r.RoleName = 'Mentor';

INSERT INTO RolePages (RoleId, PageId, CanView, CanEdit)
SELECT r.RoleId, p.PageId, 1, 0
FROM Roles r
JOIN Pages p ON p.PageKey = 'INTERN_DASHBOARD'
WHERE r.RoleName = 'Intern';
