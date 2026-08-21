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
    public string? Organization { get; set; }
    public string? Division { get; set; }
    public List<DateOnly> AvailableDates { get; set; } = new();
    public List<string> AvailableLocations { get; set; } = new();
    public List<string> AvailableEmployees { get; set; } = new();
    public List<string> AvailableUnits { get; set; } = new();
    public List<string> AvailableOrganizations { get; set; } = new();
    public List<string> AvailableDivisions { get; set; } = new();
    public List<ChartSeries> AbsencesByLocation { get; set; } = new();
    public List<ChartSeries> AbsencesByDay { get; set; } = new();
    public List<ChartSeries> AbsencesByDayOfWeek { get; set; } = new();
    public List<ChartSeries> AbsencesByEmployee { get; set; } = new();
    public List<StackedBarSeries> AbsencesByEmployeeLocation { get; set; } = new();
    public List<string> EmployeeLocationCategories { get; set; } = new();
    public List<ChartSeries> TopLocationsByEmployees { get; set; } = new();
    public List<LocationSummary> TopLocations { get; set; } = new();
}

public class DashboardFilter
{
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public List<string> Location { get; set; } = new();
    public string? Employee { get; set; }
    public string? Unit { get; set; }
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
