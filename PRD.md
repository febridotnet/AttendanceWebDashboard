# Product Requirements Document (PRD)

## AttendanceDashboard

**Version**: 1.0
**Date**: September 1, 2026
**Status**: Active Development

---

## 1. Product Overview

AttendanceDashboard is a web-based application built with ASP.NET Core 9.0 that enables HR administrators to track, visualize, and report on employee attendance and absence data. The system ingests attendance data from Excel exports (via PowerApps) into SQL Server, then presents actionable insights through interactive dashboards, charts, and exportable reports.

---

## 2. Problem Statement

- Employee absence data is scattered across Excel files with no centralized visibility
- HR teams lack real-time dashboards to monitor absence trends across locations and departments
- Manual tracking of notification escalations (Panggilan I, II, Diskualifikasi) is error-prone
- No automated way to identify employees with excessive absences requiring disciplinary action

---

## 3. Target Users

| Role | Description |
|------|-------------|
| HR Manager | Views dashboards, exports reports, monitors absence trends |
| HR Administrator | Imports attendance data, manages filters, reviews notification lists |
| Department Head | Reviews absence details for their unit/division |

---

## 4. Functional Requirements

### 4.1 Dashboard (Core)

**FR-001**: The system shall display a dashboard with summary statistics:
- Total attendance records
- Total absence days
- Total unique employees with absences
- Total locations affected

**FR-002**: The system shall support the following filters:
- Date range (DateFrom, DateTo)
- Location (multi-select)
- Employee name
- Unit
- Position
- Organization
- Division

**FR-003**: The system shall persist filter selections across page navigation.

### 4.2 Charts & Visualizations

**FR-004**: The system shall display the following charts (Chart.js 4.4.9):

| Chart | Type | Description |
|-------|------|-------------|
| Absences by Day | Line | Daily absence count over selected date range |
| Absences by Day of Week | Bar | Absence distribution across weekdays |
| Top 15 Locations | Pie | Locations with highest absence days |
| Top 15 Employees | Bar | Employees with most absence days |
| Employee-Location Stacked Bar | Stacked Bar | Top 15 employees broken down by location |
| Top Locations by Employee Count | Bar | Locations with most unique absent employees |

**FR-005**: Charts shall be interactive (hover tooltips, click events where applicable).

**FR-006**: The daily absence line chart shall fill in zero-values for dates with no absences within the selected range.

### 4.3 Location Summary Table

**FR-007**: The system shall display a table of all locations sorted by total absence days (descending), showing:
- Location name
- Employee count
- Absence days
- Record count

**FR-008**: The system shall provide an Excel export button for the location summary (ClosedXML).

### 4.4 Employee List

**FR-009**: The system shall display a paginated list of employees (10 per page) with:
- NIK
- Employee name
- Location
- Unit
- Position
- Organization
- Division
- Total absence days

**FR-010**: The system shall support Excel export of the full employee list.

**FR-011**: Clicking an employee name shall navigate to their detailed absence view.

### 4.5 Employee Absence Detail

**FR-012**: The system shall display a detail view for a single employee showing:
- Employee name and total absence days
- Chronological list of all absence dates with location, unit, position, org, division

### 4.6 Notification Report

**FR-013**: The system shall display notification escalation counts:
- **Panggilan I** (First Warning): Employees with `FirstNotif = 1`
- **Panggilan II** (Second Warning): Employees with `SecondNotif = 1`
- **Diskualifikasi** (Disqualification): Employees with `ThirdNotif = 1`

**FR-014**: Each notification category shall be clickable to view the list of employees in that category.

**FR-015**: The system shall support Excel export of the notification report.

### 4.7 Data Importer

**FR-016**: A console application shall import attendance data from Excel files into SQL Server.

**FR-017**: The importer shall:
1. Read Excel columns: ID, NIK, EmpName, Email, LocationID, LocationName, Unit, Position, Organization, Division, Month, Year, Count, DetailDate, IsEmailSent, FirstNotif, FirstNotifDate, SecondNotif, SecondNotifDate, ThirdNotif, ThirdNotifDate, __PowerAppsId__
2. Execute schema SQL (truncate + recreate tables)
3. Insert rows into `dbo.AttendanceRecords`
4. Split `DetailDate` pipe-delimited strings (`yyyyMMdd|yyyyMMdd|...`) into individual rows in `dbo.AbsenceDates`
5. Handle duplicate key errors gracefully (skip duplicates)

**FR-018**: The importer shall accept command-line arguments: `[excelPath] [connectionString] [schemaPath]`

### 4.8 Localization

**FR-019**: The system shall support 12 languages via resource files:
- Czech (cs), German (de), Spanish (es), French (fr), Italian (it), Japanese (ja), Korean (ko), Polish (pl), Portuguese-Brazil (pt-BR), Russian (ru), Turkish (tr), Chinese Simplified (zh-Hans), Chinese Traditional (zh-Hant)

---

## 5. Non-Functional Requirements

### 5.1 Performance

**NFR-001**: Dashboard load time shall not exceed 5 seconds for up to 100,000 absence records.

**NFR-002**: Excel export shall complete within 10 seconds for up to 10,000 rows.

### 5.2 Security

**NFR-003**: SQL queries shall use parameterized statements to prevent SQL injection.

**NFR-004**: Connection strings shall be stored in `appsettings.json` (not hardcoded in production).

**NFR-005**: The application shall use HTTPS redirection.

### 5.3 Compatibility

**NFR-006**: The application shall target .NET 9.0 runtime.

**NFR-007**: The UI shall be responsive (Bootstrap 5) and support modern browsers (Chrome, Firefox, Edge).

### 5.4 Reliability

**NFR-008**: Database connections shall use proper disposal patterns (`using` statements).

**NFR-009**: The importer shall use database transactions for batch inserts.

---

## 6. Database Schema

### 6.1 AttendanceRecords

| Column | Type | Description |
|--------|------|-------------|
| RecordKey | NVARCHAR | Primary key |
| NIK | NVARCHAR | Employee ID |
| EmpName | NVARCHAR | Employee name |
| Email | NVARCHAR | Employee email |
| LocationID | INT | Location identifier |
| LocationName | NVARCHAR | Location name |
| Unit | NVARCHAR | Department unit |
| Position | NVARCHAR | Job position |
| Organization | NVARCHAR | Organization |
| Division | NVARCHAR | Division |
| Month | INT | Attendance month |
| Year | INT | Attendance year |
| AbsenceCount | INT | Number of absence days |
| DetailDate | NVARCHAR | Pipe-delimited absence dates |
| IsEmailSent | BIT | Notification email sent flag |
| FirstNotif | INT | First warning flag |
| FirstNotifDate | NVARCHAR | First warning date |
| SecondNotif | INT | Second warning flag |
| SecondNotifDate | NVARCHAR | Second warning date |
| ThirdNotif | INT | Disqualification flag |
| ThirdNotifDate | NVARCHAR | Disqualification date |
| PowerAppsId | NVARCHAR | PowerApps source ID |

### 6.2 AbsenceDates

| Column | Type | Description |
|--------|------|-------------|
| RecordKey | NVARCHAR | FK to AttendanceRecords |
| AbsenceDate | DATE | Individual absence date |
| NIK | NVARCHAR | Employee ID |
| EmpName | NVARCHAR | Employee name |
| LocationName | NVARCHAR | Location name |
| Unit | NVARCHAR | Department unit |
| Position | NVARCHAR | Job position |
| Organization | NVARCHAR | Organization |
| Division | NVARCHAR | Division |

---

## 7. Tech Stack

| Component | Technology | Version |
|-----------|-----------|---------|
| Runtime | .NET | 9.0 |
| Web Framework | ASP.NET Core MVC | 9.0 |
| Database | SQL Server | - |
| DB Driver | Microsoft.Data.SqlClient | 7.0.2 |
| Excel Library | ClosedXML | 0.105.1 |
| Charting | Chart.js | 4.4.9 |
| Select Controls | TomSelect | 2.3.1 |
| CSS Framework | Bootstrap | 5.x |
| Client Scripts | jQuery + jQuery Validation | - |

---

## 8. API Endpoints

| Method | Path | Description |
|--------|------|-------------|
| GET | `/` | Dashboard index (with filter query params) |
| GET | `/Home/ExportLocationSummary` | Excel export — location summary |
| GET | `/Home/ExportEmployeeList` | Excel export — employee list |
| GET | `/Home/NotificationReport` | Notification report page |
| GET | `/Home/ExportNotificationReport` | Excel export — notification report |
| GET | `/Home/EmployeeNotifDetail` | Employee list by notification type |
| GET | `/Home/EmployeeAbsenceDetail` | Single employee absence details |
| GET | `/Home/EmployeeList` | Paginated employee list |
| GET | `/Home/Privacy` | Privacy page |
| GET | `/Home/Error` | Error page |

---

## 9. Future Enhancements (Backlog)

| ID | Description | Priority |
|----|-------------|----------|
| FE-001 | User authentication & role-based access control | High |
| FE-002 | Scheduled auto-import from network share or API | High |
| FE-003 | Email notification automation for warnings | Medium |
| FE-004 | Real-time dashboard updates via SignalR | Medium |
| FE-005 | Dark mode toggle | Low |
| FE-006 | PDF export for reports | Low |
| FE-007 | Custom date range presets (last 7/30/90 days) | Low |
| FE-008 | Drill-down from charts to detailed data | Medium |
| FE-009 | Multi-language UI toggle (currently resource-based) | Medium |
| FE-010 | Audit logging for data imports | Medium |

---

## 10. Assumptions

1. The SQL Server database is accessible from the application host
2. Excel source files follow the expected column structure from PowerApps export
3. The importer runs in a trusted environment (connection string may be in source for dev)
4. No more than 10,000 unique employees will be tracked simultaneously
5. Absence data is imported in batches, not real-time

---

## 11. Success Metrics

| Metric | Target |
|--------|--------|
| Dashboard load time (p95) | < 5 seconds |
| Data import time (10k rows) | < 2 minutes |
| Excel export time (10k rows) | < 10 seconds |
| User satisfaction (HR team) | > 80% positive feedback |
| Data accuracy | 100% parity with source Excel |
