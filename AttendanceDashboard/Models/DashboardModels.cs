namespace AttendanceDashboard.Models;

public class DashboardViewModel
{
    public int TotalRecords { get; set; }
    public int TotalAbsenceDays { get; set; }
    public int TotalEmployees { get; set; }
    public int TotalLocations { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public List<string> Location { get; set; } = new();
    public string? Employee { get; set; }
    public string? Unit { get; set; }
    public string? Position { get; set; }
    public string? Organization { get; set; }
    public string? Division { get; set; }
    public List<DateOnly> AvailableDates { get; set; } = new();
    public List<string> AvailableLocations { get; set; } = new();
    public List<string> AvailableEmployees { get; set; } = new();
    public List<string> AvailableUnits { get; set; } = new();
    public List<string> AvailablePositions { get; set; } = new();
    public List<string> AvailableOrganizations { get; set; } = new();
    public List<string> AvailableDivisions { get; set; } = new();
    public List<ChartSeries> AbsencesByLocation { get; set; } = new();
    public List<ChartSeries> AbsencesByDay { get; set; } = new();
    public List<ChartSeries> AbsencesByDayOfWeek { get; set; } = new();
    public List<ChartSeries> AbsencesByEmployee { get; set; } = new();
    public List<StackedBarSeries> AbsencesByEmployeeLocation { get; set; } = new();
    public List<string> EmployeeLocationCategories { get; set; } = new();
    public List<ChartSeries> TopLocationsByEmployees { get; set; } = new();
    public List<ChartSeries> EmployeesByMonth { get; set; } = new();
    public List<LocationSummary> TopLocations { get; set; } = new();
}

public class DashboardFilter
{
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public List<string> Location { get; set; } = new();
    public string? Employee { get; set; }
    public string? Unit { get; set; }
    public string? Position { get; set; }
    public string? Organization { get; set; }
    public string? Division { get; set; }
}

public class ChartSeries
{
    public string Label { get; set; } = "";
    public double Value { get; set; }
}

public class LocationSummary
{
    public string LocationName { get; set; } = "";
    public int Employees { get; set; }
    public int AbsenceDays { get; set; }
    public int Records { get; set; }
}

public class StackedBarSeries
{
    public string Label { get; set; } = "";
    public Dictionary<string, double> Values { get; set; } = new();
}

public class NotificationReportViewModel
{
    public int PanggilanI { get; set; }
    public int PanggilanII { get; set; }
    public int Diskualifikasi { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public List<string> Location { get; set; } = new();
    public string? Employee { get; set; }
    public string? Unit { get; set; }
    public string? Position { get; set; }
    public string? Organization { get; set; }
    public string? Division { get; set; }
    public List<DateOnly> AvailableDates { get; set; } = new();
    public List<string> AvailableLocations { get; set; } = new();
    public List<string> AvailableEmployees { get; set; } = new();
    public List<string> AvailableUnits { get; set; } = new();
    public List<string> AvailablePositions { get; set; } = new();
    public List<string> AvailableOrganizations { get; set; } = new();
    public List<string> AvailableDivisions { get; set; } = new();
}

public class EmployeeNotifDetail
{
    public string? Nik { get; set; }
    public string EmpName { get; set; } = "";
    public string LocationName { get; set; } = "";
    public string? Unit { get; set; }
    public string? Position { get; set; }
    public string? Organization { get; set; }
    public string? Division { get; set; }
    public int TotalAbsenceDays { get; set; }
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

public class EmployeeAbsenceDetail
{
    public string? Nik { get; set; }
    public string EmpName { get; set; } = "";
    public DateOnly AbsenceDate { get; set; }
    public string LocationName { get; set; } = "";
    public string? Unit { get; set; }
    public string? Position { get; set; }
    public string? Organization { get; set; }
    public string? Division { get; set; }
}

public class EmployeeAbsenceDetailViewModel
{
    public string EmpName { get; set; } = "";
    public int TotalAbsenceDays { get; set; }
    public List<EmployeeAbsenceDetail> Absences { get; set; } = new();
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public List<string> Location { get; set; } = new();
}

public class AttendanceReportRow
{
    public string RecordKey { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string DetailDate { get; set; } = "";
    public bool IsEmailSent { get; set; }
    public bool FirstWarningSent { get; set; }
    public bool SecondWarningSent { get; set; }
    public bool ThirdWarningSent { get; set; }
    public bool HasFiveConsecutiveDays { get; set; }
}

public class AttendanceReportResult
{
    public int Draw { get; set; }
    public int RecordsTotal { get; set; }
    public int RecordsFiltered { get; set; }
    public List<AttendanceReportRow> Data { get; set; } = new();
}

public class FirstWarningReportRecord
{
    public string RecordKey { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string LocationName { get; set; } = "";
    public bool FirstWarningSent { get; set; }
    public DateOnly? FirstFiveDayAbsenceDate { get; set; }
}
