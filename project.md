# AttendanceDashboard

ASP.NET Core 9.0 web application for tracking and visualizing employee attendance/absence data.

## Project Structure

```
WebDashboard/
├── AttendanceDashboard/         # Main ASP.NET Core web app
│   ├── Controllers/             # HomeController (Index, Export, Privacy, Error, NotificationReport)
│   ├── Models/                  # DashboardViewModel, DashboardFilter, ChartSeries, LocationSummary, StackedBarSeries, NotificationReportViewModel
│   ├── Services/                # AttendanceService (SQL data access, filtering, reporting)
│   ├── Views/                   # Razor views (Home/Index.cshtml, Shared)
│   ├── wwwroot/                 # Static assets (css, js, lib/bootstrap, lib/jquery, lib/jquery-validation)
│   ├── appsettings.json         # Configuration (connection strings)
│   └── AttendanceDashboard.csproj
├── product/
│   ├── web/                     # Localized web app (12 language resources: cs, de, es, fr, it, ja, ko, pl, pt-BR, ru, tr, zh-Hans/zh-Hant)
│   └── importer/                # Data importer project
└── AttendanceDataImporter/      # Additional project
```

## Key Features

- **Dashboard**: View attendance records with filters (date range, location, employee, unit, organization, division)
- **Statistics Cards**: Total records, absence days, employees, locations
- **Charts** (Chart.js 4.4.9):
  - Absences by day (line chart)
  - Absences by day of week (bar chart)
  - Top 15 locations by absence days (pie chart)
  - Top 15 employees by absence days (bar chart)
  - Employee-location stacked bar chart
  - Top locations by employee count
- **Excel Export**: Location summary and notification reports via ClosedXML
- **Localization**: 12 language resource files
- **Enhanced UI**: TomSelect for dropdown select boxes, Bootstrap 5 styling

## Tech Stack

- **ASP.NET Core 9.0** (`net9.0` target framework)
- **SQL Server** connectivity via `Microsoft.Data.SqlClient` v7.0.2
- **ClosedXML** v0.105.1 for Excel generation
- **Chart.js** 4.4.9 for data visualization
- **TomSelect** 2.3.1 for enhanced select boxes
- **Bootstrap 5** for UI components

## Database

Queries against tables:
- `dbo.AttendanceRecords` - main attendance records
- `dbo.AbsenceDates` - absence date tracking

Filters supported: `DateFrom`, `DateTo`, `Location` (multi-select), `Employee`, `Unit`, `Organization`, `Division`

## Key Files

- `AttendanceDashboard/Program.cs` - App entry point, configures services and middleware
- `AttendanceDashboard/Services/AttendanceService.cs` - Core data access logic, query methods, Excel export
- `AttendanceDashboard/Models/DashboardModels.cs` - View models and filter classes
- `Views/Home/Index.cshtml` - Main dashboard view with charts and filters
- `wwwroot/css/site.css` / `wwwroot/js/site.js` - Custom styles and scripts