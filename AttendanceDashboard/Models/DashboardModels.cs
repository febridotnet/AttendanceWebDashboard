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
    public string? Location { get; set; }
    public string? Employee { get; set; }
    public List<DateOnly> AvailableDates { get; set; } = new();
    public List<string> AvailableLocations { get; set; } = new();
    public List<string> AvailableEmployees { get; set; } = new();
    public List<ChartSeries> AbsencesByLocation { get; set; } = new();
    public List<ChartSeries> AbsencesByDay { get; set; } = new();
    public List<ChartSeries> AbsencesByDayOfWeek { get; set; } = new();
    public List<ChartSeries> AbsencesByEmployee { get; set; } = new();
    public List<LocationSummary> TopLocations { get; set; } = new();
}

public class DashboardFilter
{
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public string? Location { get; set; }
    public string? Employee { get; set; }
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
