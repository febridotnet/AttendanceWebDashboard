using System.Data;
using System.Globalization;
using AttendanceDashboard.Models;
using Microsoft.Data.SqlClient;

namespace AttendanceDashboard.Services;

public class AttendanceService
{
    private readonly string _connectionString;

    public AttendanceService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    public DashboardViewModel GetDashboard(DashboardFilter? filter)
    {
        filter ??= new DashboardFilter();
        var vm = new DashboardViewModel
        {
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo,
            Location = filter.Location,
            Employee = filter.Employee
        };

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        vm.AvailableDates = QueryDates(conn);
        vm.AvailableLocations = QueryStrings(conn, "SELECT DISTINCT LocationName FROM dbo.AttendanceRecords ORDER BY LocationName");
        vm.AvailableEmployees = QueryStrings(conn, "SELECT DISTINCT EmpName FROM dbo.AttendanceRecords ORDER BY EmpName");

        if (vm.AvailableDates.Count > 0)
        {
            var latest = vm.AvailableDates[^1];
            vm.Month = latest.Month;
            vm.Year = latest.Year;
        }

        var (where, parameters) = BuildFilter(filter);

        using (var cmd = new SqlCommand($@"
            SELECT
                (SELECT COUNT(DISTINCT RecordKey) FROM dbo.AbsenceDates{where}) AS Records,
                (SELECT COUNT(DISTINCT EmpName) FROM dbo.AbsenceDates{where}) AS Employees,
                (SELECT COUNT(DISTINCT LocationName) FROM dbo.AbsenceDates{where}) AS Locations,
                (SELECT COUNT(*) FROM dbo.AbsenceDates{where}) AS AbsenceDays", conn))
        {
            cmd.Parameters.AddRange(CloneParameters(parameters));
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                vm.TotalRecords = reader.GetInt32(0);
                vm.TotalEmployees = reader.GetInt32(1);
                vm.TotalLocations = reader.GetInt32(2);
                vm.TotalAbsenceDays = reader.GetInt32(3);
            }
        }

        var dayStart = filter.DateFrom ?? (vm.Month > 0 ? new DateOnly(vm.Year, vm.Month, 1) : DateOnly.MinValue);
        var dayEnd = filter.DateTo ?? (vm.Month > 0 ? new DateOnly(vm.Year, vm.Month, DateTime.DaysInMonth(vm.Year, vm.Month)) : DateOnly.MinValue);

        vm.AbsencesByDay = QueryList(conn, $@"
            SELECT CONVERT(nvarchar(10), AbsenceDate, 120) AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY AbsenceDate
            ORDER BY AbsenceDate", parameters);

        if (dayStart != DateOnly.MinValue)
            vm.AbsencesByDay = FillDailySeries(vm.AbsencesByDay, dayStart, dayEnd);

        vm.AbsencesByDayOfWeek = QueryList(conn, $@"
            SELECT DATENAME(weekday, AbsenceDate) AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY DATENAME(weekday, AbsenceDate)
            ORDER BY MIN(DATEPART(weekday, AbsenceDate))", parameters);

        vm.AbsencesByLocation = QueryList(conn, $@"
            SELECT TOP 15 LocationName AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY LocationName
            ORDER BY COUNT(*) DESC", parameters);

        vm.AbsencesByEmployee = QueryList(conn, $@"
            SELECT TOP 15 EmpName AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY EmpName
            ORDER BY COUNT(*) DESC", parameters);

        vm.TopLocations = QueryLocations(conn, where, parameters);

        return vm;
    }

    private static (string Where, List<SqlParameter> Parameters) BuildFilter(DashboardFilter filter)
    {
        var conditions = new List<string>();
        var parameters = new List<SqlParameter>();

        if (filter.DateFrom.HasValue)
        {
            conditions.Add("AbsenceDate >= @DateFrom");
            parameters.Add(new SqlParameter("@DateFrom", SqlDbType.Date)
            {
                Value = filter.DateFrom.Value.ToDateTime(TimeOnly.MinValue)
            });
        }

        if (filter.DateTo.HasValue)
        {
            conditions.Add("AbsenceDate <= @DateTo");
            parameters.Add(new SqlParameter("@DateTo", SqlDbType.Date)
            {
                Value = filter.DateTo.Value.ToDateTime(TimeOnly.MinValue)
            });
        }

        if (!string.IsNullOrWhiteSpace(filter.Location))
        {
            conditions.Add("LocationName = @Loc");
            parameters.Add(new SqlParameter("@Loc", SqlDbType.NVarChar, 200) { Value = filter.Location });
        }

        if (!string.IsNullOrWhiteSpace(filter.Employee))
        {
            conditions.Add("EmpName = @Emp");
            parameters.Add(new SqlParameter("@Emp", SqlDbType.NVarChar, 200) { Value = filter.Employee });
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : "";
        return (where, parameters);
    }

    private static List<ChartSeries> FillDailySeries(List<ChartSeries> daily, DateOnly start, DateOnly end)
    {
        if (start > end)
            (start, end) = (end, start);

        var lookup = daily.ToDictionary(
            x => DateOnly.ParseExact(x.Label, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            x => x.Value);

        var result = new List<ChartSeries>();
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            result.Add(new ChartSeries
            {
                Label = d.ToString("dd MMM"),
                Value = lookup.TryGetValue(d, out var value) ? value : 0
            });
        }
        return result;
    }

    private static SqlParameter[] CloneParameters(List<SqlParameter> parameters)
    {
        var clones = new SqlParameter[parameters.Count];
        for (int i = 0; i < parameters.Count; i++)
        {
            var p = parameters[i];
            clones[i] = new SqlParameter(p.ParameterName, p.SqlDbType, p.Size) { Value = p.Value };
        }
        return clones;
    }

    private static List<ChartSeries> QueryList(SqlConnection conn, string sql, List<SqlParameter>? parameters = null)
    {
        var result = new List<ChartSeries>();
        using var cmd = new SqlCommand(sql, conn);
        if (parameters is { Count: > 0 })
            cmd.Parameters.AddRange(CloneParameters(parameters));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ChartSeries
            {
                Label = reader.GetString(0),
                Value = reader.GetInt32(1)
            });
        }
        return result;
    }

    private static List<LocationSummary> QueryLocations(SqlConnection conn, string where, List<SqlParameter> parameters)
    {
        var result = new List<LocationSummary>();
        using var cmd = new SqlCommand($@"
            SELECT LocationName,
                   COUNT(DISTINCT EmpName) AS Employees,
                   COUNT(*) AS AbsenceDays,
                   COUNT(DISTINCT RecordKey) AS Records
            FROM dbo.AbsenceDates{where}
            GROUP BY LocationName
            ORDER BY COUNT(*) DESC", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new LocationSummary
            {
                LocationName = reader.GetString(0),
                Employees = reader.GetInt32(1),
                AbsenceDays = reader.GetInt32(2),
                Records = reader.GetInt32(3)
            });
        }
        return result;
    }

    private static List<DateOnly> QueryDates(SqlConnection conn)
    {
        var result = new List<DateOnly>();
        using var cmd = new SqlCommand("SELECT DISTINCT AbsenceDate FROM dbo.AbsenceDates ORDER BY AbsenceDate", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(reader.GetFieldValue<DateOnly>(0));
        }
        return result;
    }

    private static List<string> QueryStrings(SqlConnection conn, string sql)
    {
        var result = new List<string>();
        using var cmd = new SqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(reader.GetString(0));
        }
        return result;
    }
}
