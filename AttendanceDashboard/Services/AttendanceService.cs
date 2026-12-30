using System.Data;
using System.Globalization;
using AttendanceDashboard.Models;
using Microsoft.Data.SqlClient;

namespace AttendanceDashboard.Services;

public class AttendanceService
{
    private const string HasFiveConsecutiveDatesSql = @"
        EXISTS
        (
            SELECT 1
            FROM dbo.AbsenceDates d1
            INNER JOIN dbo.AbsenceDates d2
                ON d2.RecordKey = d1.RecordKey
                AND d2.AbsenceDate = DATEADD(day, 1, d1.AbsenceDate)
            INNER JOIN dbo.AbsenceDates d3
                ON d3.RecordKey = d1.RecordKey
                AND d3.AbsenceDate = DATEADD(day, 2, d1.AbsenceDate)
            INNER JOIN dbo.AbsenceDates d4
                ON d4.RecordKey = d1.RecordKey
                AND d4.AbsenceDate = DATEADD(day, 3, d1.AbsenceDate)
            INNER JOIN dbo.AbsenceDates d5
                ON d5.RecordKey = d1.RecordKey
                AND d5.AbsenceDate = DATEADD(day, 4, d1.AbsenceDate)
            WHERE d1.RecordKey = ar.RecordKey
        )";

    private readonly string _connectionString;

    public AttendanceService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    public DashboardViewModel GetDashboard(DashboardFilter? filter)
    {
        filter ??= new DashboardFilter();
        filter.Location = (filter.Location ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var vm = new DashboardViewModel
        {
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo,
            Location = filter.Location,
            Employee = filter.Employee,
            Unit = filter.Unit,
            Position = filter.Position,
            Organization = filter.Organization,
            Division = filter.Division
        };

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        vm.AvailableDates = QueryDates(conn);
        vm.AvailableLocations = QueryStrings(conn, "SELECT DISTINCT LocationName FROM dbo.AttendanceRecords ORDER BY LocationName");
        vm.AvailableEmployees = QueryStrings(conn, "SELECT DISTINCT EmpName FROM dbo.AttendanceRecords ORDER BY EmpName");
        vm.AvailableUnits = QueryStrings(conn, "SELECT DISTINCT Unit FROM dbo.AbsenceDates WHERE Unit IS NOT NULL AND Unit <> '' ORDER BY Unit");
        vm.AvailablePositions = QueryStrings(conn, "SELECT DISTINCT Position FROM dbo.AbsenceDates WHERE Position IS NOT NULL AND Position <> '' ORDER BY Position");
        vm.AvailableOrganizations = QueryStrings(conn, "SELECT DISTINCT Organization FROM dbo.AbsenceDates WHERE Organization IS NOT NULL AND Organization <> '' ORDER BY Organization");
        vm.AvailableDivisions = QueryStrings(conn, "SELECT DISTINCT Division FROM dbo.AbsenceDates WHERE Division IS NOT NULL AND Division <> '' ORDER BY Division");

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
            SELECT TOP 10 LocationName AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY LocationName
            ORDER BY COUNT(*) DESC", parameters);

        vm.AbsencesByEmployee = QueryList(conn, $@"
            SELECT TOP 10 EmpName AS Label, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY EmpName
            ORDER BY COUNT(*) DESC", parameters);

        vm.TopLocations = QueryLocations(conn, where, parameters);

        var empLocRows = QueryEmployeeLocations(conn, where, parameters);
        (vm.AbsencesByEmployeeLocation, vm.EmployeeLocationCategories) = BuildEmployeeLocationSeries(empLocRows, 10);
        vm.TopLocationsByEmployees = QueryList(conn, $@"
            SELECT TOP 10 LocationName AS Label, COUNT(DISTINCT EmpName) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY LocationName
            ORDER BY COUNT(DISTINCT EmpName) DESC", parameters);

        var empMonthYear = filter.DateFrom?.Year ?? filter.DateTo?.Year ?? vm.Year;
        var (empMonthWhere, empMonthParams) = BuildFilter(new DashboardFilter
        {
            Location = filter.Location,
            Employee = filter.Employee,
            Unit = filter.Unit,
            Position = filter.Position,
            Organization = filter.Organization,
            Division = filter.Division
        });
        var yearParam = new SqlParameter("@Year", empMonthYear);
        empMonthParams.Add(yearParam);
        var empMonthWhereYear = empMonthWhere.Length > 0
            ? empMonthWhere + $" AND YEAR(AbsenceDate) = @Year"
            : $" WHERE YEAR(AbsenceDate) = @Year";
        vm.EmployeesByMonth = FillMonthlySeries(
            QueryList(conn, $@"
                SELECT FORMAT(AbsenceDate, 'yyyy-MM') AS Label, COUNT(DISTINCT EmpName) AS N
                FROM dbo.AbsenceDates{empMonthWhereYear}
                GROUP BY FORMAT(AbsenceDate, 'yyyy-MM')
                ORDER BY FORMAT(AbsenceDate, 'yyyy-MM')", empMonthParams),
            empMonthYear);

        return vm;
    }

    public PagedResult<EmployeeNotifDetail> GetEmployeeList(DashboardFilter filter, int page, int pageSize)
    {
        filter ??= new DashboardFilter();
        filter.Location = (filter.Location ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        var (where, parameters) = BuildFilter(filter);

        int totalCount;
        using (var countCmd = new SqlCommand($@"
            SELECT COUNT(*)
            FROM (SELECT DISTINCT EmpName FROM dbo.AbsenceDates{where}) AS t", conn))
        {
            countCmd.Parameters.AddRange(CloneParameters(parameters));
            totalCount = (int)countCmd.ExecuteScalar();
        }

        var offset = (page - 1) * pageSize;
        using var cmd = new SqlCommand($@"
            SELECT NIK, EmpName, LocationName, Unit, Position, Organization, Division, COUNT(*) AS AbsenceDays
            FROM dbo.AbsenceDates{where}
            GROUP BY NIK, EmpName, LocationName, Unit, Position, Organization, Division
            ORDER BY EmpName
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));
        cmd.Parameters.AddWithValue("@Offset", offset);
        cmd.Parameters.AddWithValue("@PageSize", pageSize);
        using var reader = cmd.ExecuteReader();
        var items = new List<EmployeeNotifDetail>();
        while (reader.Read())
        {
            items.Add(new EmployeeNotifDetail
            {
                Nik = reader.IsDBNull(0) ? null : reader.GetString(0),
                EmpName = reader.GetString(1),
                LocationName = reader.GetString(2),
                Unit = reader.IsDBNull(3) ? null : reader.GetString(3),
                Position = reader.IsDBNull(4) ? null : reader.GetString(4),
                Organization = reader.IsDBNull(5) ? null : reader.GetString(5),
                Division = reader.IsDBNull(6) ? null : reader.GetString(6),
                TotalAbsenceDays = reader.GetInt32(7)
            });
        }

        return new PagedResult<EmployeeNotifDetail>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public NotificationReportViewModel GetNotificationReport(DashboardFilter? filter)
    {
        filter ??= new DashboardFilter();
        filter.Location = (filter.Location ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var vm = new NotificationReportViewModel
        {
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo,
            Location = filter.Location,
            Employee = filter.Employee,
            Unit = filter.Unit,
            Position = filter.Position,
            Organization = filter.Organization,
            Division = filter.Division
        };

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        vm.AvailableDates = QueryDates(conn);
        vm.AvailableLocations = QueryStrings(conn, "SELECT DISTINCT LocationName FROM dbo.AttendanceRecords ORDER BY LocationName");
        vm.AvailableEmployees = QueryStrings(conn, "SELECT DISTINCT EmpName FROM dbo.AttendanceRecords ORDER BY EmpName");
        vm.AvailableUnits = QueryStrings(conn, "SELECT DISTINCT Unit FROM dbo.AbsenceDates WHERE Unit IS NOT NULL AND Unit <> '' ORDER BY Unit");
        vm.AvailablePositions = QueryStrings(conn, "SELECT DISTINCT Position FROM dbo.AbsenceDates WHERE Position IS NOT NULL AND Position <> '' ORDER BY Position");
        vm.AvailableOrganizations = QueryStrings(conn, "SELECT DISTINCT Organization FROM dbo.AbsenceDates WHERE Organization IS NOT NULL AND Organization <> '' ORDER BY Organization");
        vm.AvailableDivisions = QueryStrings(conn, "SELECT DISTINCT Division FROM dbo.AbsenceDates WHERE Division IS NOT NULL AND Division <> '' ORDER BY Division");

        var (where, parameters) = BuildFilterForAttendanceRecords(filter);

        using (var cmd = new SqlCommand($@"
            SELECT
                COUNT(DISTINCT CASE WHEN FirstNotif = 1 THEN ar.EmpName END) AS PanggilanI,
                COUNT(DISTINCT CASE WHEN SecondNotif = 1 THEN ar.EmpName END) AS PanggilanII,
                COUNT(DISTINCT CASE WHEN ThirdNotif = 1 THEN ar.EmpName END) AS Diskualifikasi
            FROM dbo.AttendanceRecords ar
            INNER JOIN dbo.AbsenceDates ad ON ar.RecordKey = ad.RecordKey
            {where}", conn))
        {
            cmd.Parameters.AddRange(CloneParameters(parameters));
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                vm.PanggilanI = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                vm.PanggilanII = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                vm.Diskualifikasi = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
            }
        }

        return vm;
    }

    public List<EmployeeNotifDetail> GetEmployeeNotifDetail(DashboardFilter filter, string notifType)
    {
        filter ??= new DashboardFilter();
        filter.Location = (filter.Location ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        var (where, parameters) = BuildFilterForAttendanceRecords(filter);

        var notifColumn = notifType switch
        {
            "second" => "ar.SecondNotif",
            "third" => "ar.ThirdNotif",
            _ => "ar.FirstNotif"
        };

        var extraWhere = where.Length > 0 ? where[" WHERE ".Length..] : "";
        var fullWhere = extraWhere.Length > 0
            ? $" WHERE {notifColumn} = 1 AND {extraWhere}"
            : $" WHERE {notifColumn} = 1";

        using var cmd = new SqlCommand($@"
            SELECT DISTINCT TOP 50 ad.NIK,
                   ar.EmpName,
                   ad.LocationName,
                   ad.Unit,
                   ad.Position,
                   ad.Organization,
                   ad.Division
            FROM dbo.AttendanceRecords ar
            INNER JOIN dbo.AbsenceDates ad ON ar.RecordKey = ad.RecordKey
            {fullWhere}", conn);

        if (parameters.Count > 0)
            cmd.Parameters.AddRange(CloneParameters(parameters));

        using var reader = cmd.ExecuteReader();
        var result = new List<EmployeeNotifDetail>();
        while (reader.Read())
        {
            result.Add(new EmployeeNotifDetail
            {
                Nik = reader.IsDBNull(0) ? "" : reader.GetString(0),
                EmpName = reader.GetString(1),
                LocationName = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Unit = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Position = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Organization = reader.IsDBNull(5) ? "" : reader.GetString(5),
                Division = reader.IsDBNull(6) ? "" : reader.GetString(6)
            });
        }

        return result;
    }

    public EmployeeAbsenceDetailViewModel GetEmployeeAbsenceDetail(DashboardFilter filter, string empName)
    {
        filter ??= new DashboardFilter();
        filter.Location = (filter.Location ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        var (where, parameters) = BuildFilter(filter);

        var empWhere = string.IsNullOrEmpty(where)
            ? " WHERE EmpName = @Emp"
            : $" AND EmpName = @Emp";

        var vm = new EmployeeAbsenceDetailViewModel
        {
            EmpName = empName ?? "",
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo,
            Location = filter.Location
        };

        using (var cmd = new SqlCommand($@"
            SELECT COUNT(*)
            FROM dbo.AbsenceDates{where}{empWhere}", conn))
        {
            cmd.Parameters.AddRange(CloneParameters(parameters));
            cmd.Parameters.AddWithValue("@Emp", empName ?? "");
            vm.TotalAbsenceDays = (int)cmd.ExecuteScalar();
        }

        using (var cmd = new SqlCommand($@"
            SELECT NIK, AbsenceDate, LocationName, Unit, Position, Organization, Division
            FROM dbo.AbsenceDates{where}{empWhere}
            ORDER BY AbsenceDate", conn))
        {
            cmd.Parameters.AddRange(CloneParameters(parameters));
            cmd.Parameters.AddWithValue("@Emp", empName ?? "");
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                vm.Absences.Add(new EmployeeAbsenceDetail
                {
                    Nik = reader.IsDBNull(0) ? null : reader.GetString(0),
                    EmpName = empName ?? "",
                    AbsenceDate = reader.GetFieldValue<DateOnly>(1),
                    LocationName = reader.GetString(2),
                    Unit = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Position = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Organization = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Division = reader.IsDBNull(6) ? null : reader.GetString(6)
                });
            }
        }

        return vm;
    }

    public AttendanceReportResult GetAttendanceReportData(
        int draw,
        int start,
        int length,
        string? search,
        int orderColumn,
        string? orderDir,
        int month,
        int year,
        string? status,
        string? employeeType)
    {
        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        var conditions = new List<string>
        {
            "[Month] = @Month",
            "[Year] = @Year"
        };
        var parameters = new List<SqlParameter>
        {
            new("@Month", month),
            new("@Year", year)
        };

        AddConsecutiveDateStatusFilter(conditions, status);
        AddEmployeeTypeFilter(conditions, parameters, employeeType);

        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(EmpName LIKE @Search OR DetailDate LIKE @Search OR Email LIKE @Search)");
            parameters.Add(new SqlParameter("@Search", $"%{search.Trim()}%"));
        }

        var where = " WHERE " + string.Join(" AND ", conditions);
        var countParameters = CloneParameters(parameters);

        int recordsTotal;
        using (var countCmd = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.AttendanceRecords WHERE [Month] = @Month AND [Year] = @Year",
            conn))
        {
            countCmd.Parameters.Add(new SqlParameter("@Month", month));
            countCmd.Parameters.Add(new SqlParameter("@Year", year));
            recordsTotal = (int)countCmd.ExecuteScalar();
        }

        int recordsFiltered;
        using (var countCmd = new SqlCommand(
            $"SELECT COUNT(*) FROM dbo.AttendanceRecords ar{where}", conn))
        {
            countCmd.Parameters.AddRange(countParameters);
            recordsFiltered = (int)countCmd.ExecuteScalar();
        }

        var orderBy = orderColumn switch
        {
            2 => "DetailDate",
            3 => "IsEmailSent",
            4 => "RecordKey",
            _ => "EmpName"
        };
        var direction = string.Equals(orderDir, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        var pageSize = length > 0 ? length : 10;
        var pageStart = Math.Max(start, 0);

        using var cmd = new SqlCommand($@"
            SELECT RecordKey, EmpName, DetailDate, IsEmailSent, FirstNotif, SecondNotif, ThirdNotif
            FROM dbo.AttendanceRecords ar
            {where}
            ORDER BY {orderBy} {direction}
            OFFSET @Start ROWS FETCH NEXT @Length ROWS ONLY", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));
        cmd.Parameters.Add(new SqlParameter("@Start", pageStart));
        cmd.Parameters.Add(new SqlParameter("@Length", pageSize));

        var data = new List<AttendanceReportRow>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var detailDate = reader.IsDBNull(2) ? null : reader.GetString(2);
            data.Add(new AttendanceReportRow
            {
                RecordKey = reader.GetString(0),
                EmployeeName = reader.GetString(1),
                DetailDate = FormatDetailDates(detailDate),
                IsEmailSent = reader.GetBoolean(3),
                FirstWarningSent = reader.GetInt32(4) == 1,
                SecondWarningSent = reader.GetInt32(5) == 1,
                ThirdWarningSent = reader.GetInt32(6) == 1,
                HasFiveConsecutiveDays = HasFiveConsecutiveDates(detailDate)
            });
        }

        return new AttendanceReportResult
        {
            Draw = draw,
            RecordsTotal = recordsTotal,
            RecordsFiltered = recordsFiltered,
            Data = data
        };
    }

    public List<AttendanceReportRow> GetAttendanceReportExport(int month, int year, string? status, string? employeeType)
    {
        var conditions = new List<string> { "[Month] = @Month", "[Year] = @Year" };
        var parameters = new List<SqlParameter>
        {
            new("@Month", month),
            new("@Year", year)
        };

        AddConsecutiveDateStatusFilter(conditions, status);
        AddEmployeeTypeFilter(conditions, parameters, employeeType);

        using var conn = new SqlConnection(_connectionString);
        conn.Open();
        using var cmd = new SqlCommand($@"
            SELECT RecordKey, EmpName, DetailDate, IsEmailSent
            FROM dbo.AttendanceRecords ar
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY EmpName", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));

        var rows = new List<AttendanceReportRow>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new AttendanceReportRow
            {
                RecordKey = reader.GetString(0),
                EmployeeName = reader.GetString(1),
                DetailDate = FormatDetailDates(reader.IsDBNull(2) ? null : reader.GetString(2)),
                IsEmailSent = reader.GetBoolean(3)
            });
        }
        return rows;
    }

    public FirstWarningReportRecord? GetFirstWarningReportRecord(string recordKey)
    {
        using var conn = new SqlConnection(_connectionString);
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT EmpName, LocationName, DetailDate, FirstNotif
            FROM dbo.AttendanceRecords
            WHERE RecordKey = @RecordKey", conn);
        cmd.Parameters.Add(new SqlParameter("@RecordKey", recordKey));

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        var detailDate = reader.IsDBNull(2) ? null : reader.GetString(2);
        return new FirstWarningReportRecord
        {
            RecordKey = recordKey,
            EmployeeName = reader.GetString(0),
            LocationName = reader.IsDBNull(1) ? "" : reader.GetString(1),
            FirstWarningSent = reader.GetInt32(3) == 1,
            FirstFiveDayAbsenceDate = GetFirstFiveConsecutiveDate(detailDate)
        };
    }

    public List<FirstWarningReportRecord> GetFirstWarningReportRecords(int month, int year, string? employeeType)
    {
        var records = new List<FirstWarningReportRecord>();
        var conditions = new List<string>
        {
            "[Month] = @Month",
            "[Year] = @Year",
            "FirstNotif = 0"
        };
        var parameters = new List<SqlParameter>
        {
            new("@Month", month),
            new("@Year", year)
        };
        AddEmployeeTypeFilter(conditions, parameters, employeeType);

        using var conn = new SqlConnection(_connectionString);
        conn.Open();
        using var cmd = new SqlCommand($@"
            SELECT RecordKey, EmpName, LocationName, DetailDate
            FROM dbo.AttendanceRecords
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY EmpName", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var detailDate = reader.IsDBNull(3) ? null : reader.GetString(3);
            var firstFiveDayAbsenceDate = GetFirstFiveConsecutiveDate(detailDate);
            if (!firstFiveDayAbsenceDate.HasValue)
                continue;

            records.Add(new FirstWarningReportRecord
            {
                RecordKey = reader.GetString(0),
                EmployeeName = reader.GetString(1),
                LocationName = reader.IsDBNull(2) ? "" : reader.GetString(2),
                FirstFiveDayAbsenceDate = firstFiveDayAbsenceDate
            });
        }

        return records;
    }

    public bool MarkFirstWarningGenerated(string recordKey)
    {
        return MarkFirstWarningsGenerated(new[] { recordKey });
    }

    public bool MarkFirstWarningsGenerated(IReadOnlyCollection<string> recordKeys)
    {
        if (recordKeys.Count == 0)
            return false;

        using var conn = new SqlConnection(_connectionString);
        conn.Open();
        using var transaction = conn.BeginTransaction();
        var generatedDate = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        foreach (var recordKey in recordKeys)
        {
            using var cmd = new SqlCommand($@"
                UPDATE ar
                SET FirstNotif = 1,
                    FirstNotifDate = @FirstNotifDate
                FROM dbo.AttendanceRecords ar
                WHERE ar.RecordKey = @RecordKey
                    AND ar.FirstNotif = 0
                    AND {HasFiveConsecutiveDatesSql}", conn, transaction);
            cmd.Parameters.Add(new SqlParameter("@RecordKey", recordKey));
            cmd.Parameters.Add(new SqlParameter("@FirstNotifDate", generatedDate));

            if (cmd.ExecuteNonQuery() != 1)
                return false;
        }

        transaction.Commit();
        return true;
    }

    private static void AddConsecutiveDateStatusFilter(List<string> conditions, string? status)
    {
        if (status == "checked")
            conditions.Add(HasFiveConsecutiveDatesSql);
        else if (status == "unchecked")
            conditions.Add($"NOT ({HasFiveConsecutiveDatesSql})");
    }

    private static void AddEmployeeTypeFilter(
        List<string> conditions,
        List<SqlParameter> parameters,
        string? employeeType)
    {
        switch (employeeType)
        {
            case "Head Office":
            case "Warehouse":
                conditions.Add("LocationName = @EmployeeTypeLocation");
                parameters.Add(new SqlParameter("@EmployeeTypeLocation", employeeType));
                break;
            case "Store":
                conditions.Add("LocationName NOT IN ('Head Office', 'Warehouse')");
                break;
        }
    }

    private static string FormatDetailDates(string? detailDate)
    {
        if (string.IsNullOrWhiteSpace(detailDate))
            return "-";

        var parsedDates = new List<(DateTime Date, string Label)>();
        var invalidDates = new List<string>();
        foreach (var value in detailDate.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                parsedDates.Add((date, date.ToString("dd MMM yyyy")));
            else
                invalidDates.Add(value);
        }

        return string.Join(Environment.NewLine, parsedDates
            .OrderBy(item => item.Date)
            .Select(item => item.Label)
            .Concat(invalidDates.OrderBy(value => value)));
    }

    private static bool HasFiveConsecutiveDates(string? detailDate)
    {
        return GetFirstFiveConsecutiveDate(detailDate).HasValue;
    }

    private static DateOnly? GetFirstFiveConsecutiveDate(string? detailDate)
    {
        if (string.IsNullOrWhiteSpace(detailDate))
            return null;

        var dates = detailDate
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => DateTime.TryParseExact(
                value,
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date) ? DateOnly.FromDateTime(date) : (DateOnly?)null)
            .Where(date => date.HasValue)
            .Select(date => date.GetValueOrDefault())
            .Distinct()
            .OrderBy(date => date)
            .ToList();

        var consecutiveDays = 1;
        for (var index = 1; index < dates.Count; index++)
        {
            consecutiveDays = dates[index].DayNumber - dates[index - 1].DayNumber == 1
                ? consecutiveDays + 1
                : 1;
            if (consecutiveDays == 5)
                return dates[index - 4];
        }

        return null;
    }

    private static (string Where, List<SqlParameter> Parameters) BuildFilterForAttendanceRecords(DashboardFilter filter)
    {
        var conditions = new List<string>();
        var parameters = new List<SqlParameter>();

        if (filter.DateFrom.HasValue)
        {
            conditions.Add("ad.AbsenceDate >= @DateFrom");
            parameters.Add(new SqlParameter("@DateFrom", SqlDbType.Date)
            {
                Value = filter.DateFrom.Value.ToDateTime(TimeOnly.MinValue)
            });
        }

        if (filter.DateTo.HasValue)
        {
            conditions.Add("ad.AbsenceDate <= @DateTo");
            parameters.Add(new SqlParameter("@DateTo", SqlDbType.Date)
            {
                Value = filter.DateTo.Value.ToDateTime(TimeOnly.MinValue)
            });
        }

        if (filter.Location is { Count: > 0 })
        {
            var placeholders = new List<string>();
            for (int i = 0; i < filter.Location.Count; i++)
            {
                var name = $"@Loc{i}";
                placeholders.Add(name);
                parameters.Add(new SqlParameter(name, SqlDbType.NVarChar, 200) { Value = filter.Location[i] });
            }
            conditions.Add($"ad.LocationName IN ({string.Join(", ", placeholders)})");
        }

        if (!string.IsNullOrWhiteSpace(filter.Employee))
        {
            conditions.Add("ad.EmpName = @Emp");
            parameters.Add(new SqlParameter("@Emp", SqlDbType.NVarChar, 200) { Value = filter.Employee });
        }

        if (!string.IsNullOrWhiteSpace(filter.Unit))
        {
            conditions.Add("ad.Unit = @Unit");
            parameters.Add(new SqlParameter("@Unit", SqlDbType.NVarChar, 200) { Value = filter.Unit });
        }

        if (!string.IsNullOrWhiteSpace(filter.Position))
        {
            conditions.Add("ad.Position = @Position");
            parameters.Add(new SqlParameter("@Position", SqlDbType.NVarChar, 200) { Value = filter.Position });
        }

        if (!string.IsNullOrWhiteSpace(filter.Organization))
        {
            conditions.Add("ad.Organization = @Organization");
            parameters.Add(new SqlParameter("@Organization", SqlDbType.NVarChar, 200) { Value = filter.Organization });
        }

        if (!string.IsNullOrWhiteSpace(filter.Division))
        {
            conditions.Add("ad.Division = @Division");
            parameters.Add(new SqlParameter("@Division", SqlDbType.NVarChar, 200) { Value = filter.Division });
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : "";
        return (where, parameters);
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

        if (filter.Location is { Count: > 0 })
        {
            var placeholders = new List<string>();
            for (int i = 0; i < filter.Location.Count; i++)
            {
                var name = $"@Loc{i}";
                placeholders.Add(name);
                parameters.Add(new SqlParameter(name, SqlDbType.NVarChar, 200) { Value = filter.Location[i] });
            }
            conditions.Add($"LocationName IN ({string.Join(", ", placeholders)})");
        }

        if (!string.IsNullOrWhiteSpace(filter.Employee))
        {
            conditions.Add("EmpName = @Emp");
            parameters.Add(new SqlParameter("@Emp", SqlDbType.NVarChar, 200) { Value = filter.Employee });
        }

        if (!string.IsNullOrWhiteSpace(filter.Unit))
        {
            conditions.Add("Unit = @Unit");
            parameters.Add(new SqlParameter("@Unit", SqlDbType.NVarChar, 200) { Value = filter.Unit });
        }

        if (!string.IsNullOrWhiteSpace(filter.Position))
        {
            conditions.Add("Position = @Position");
            parameters.Add(new SqlParameter("@Position", SqlDbType.NVarChar, 200) { Value = filter.Position });
        }

        if (!string.IsNullOrWhiteSpace(filter.Organization))
        {
            conditions.Add("Organization = @Organization");
            parameters.Add(new SqlParameter("@Organization", SqlDbType.NVarChar, 200) { Value = filter.Organization });
        }

        if (!string.IsNullOrWhiteSpace(filter.Division))
        {
            conditions.Add("Division = @Division");
            parameters.Add(new SqlParameter("@Division", SqlDbType.NVarChar, 200) { Value = filter.Division });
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

    private static List<ChartSeries> FillMonthlySeries(List<ChartSeries> monthly, int year)
    {
        var lookup = monthly.ToDictionary(x => x.Label, x => x.Value);

        var result = new List<ChartSeries>();
        for (int m = 1; m <= 12; m++)
        {
            var key = $"{year}-{m:D2}";
            result.Add(new ChartSeries
            {
                Label = new DateTime(year, m, 1).ToString("MMM yyyy"),
                Value = lookup.TryGetValue(key, out var value) ? value : 0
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

     //   using var cmd = new SqlCommand($@"
	    //select LOCATIONNAME, count(EmpName) Employees,0 as AbsenceDays, 0 as Records
	    //from dbo.absenceDates{where}
	    //group by LocationName;", conn);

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

    private static List<(string Employee, string Location, int Count)> QueryEmployeeLocations(SqlConnection conn, string where, List<SqlParameter> parameters)
    {
        var result = new List<(string Employee, string Location, int Count)>();
        using var cmd = new SqlCommand($@"
            SELECT EmpName, LocationName, COUNT(*) AS N
            FROM dbo.AbsenceDates{where}
            GROUP BY EmpName, LocationName", conn);
        cmd.Parameters.AddRange(CloneParameters(parameters));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add((reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
        }
        return result;
    }

    private static (List<StackedBarSeries> Series, List<string> Categories) BuildEmployeeLocationSeries(
        List<(string Employee, string Location, int Count)> rows, int topLocations)
    {
        var topEmp = rows
            .GroupBy(x => x.Employee)
            .OrderByDescending(g => g.Sum(x => x.Count))
            .Take(15)
            .Select(g => (Name: g.Key, Values: g.ToDictionary(x => x.Location, x => (double)x.Count)))
            .ToList();

        var categories = rows
            .GroupBy(x => x.Location)
            .OrderByDescending(g => g.Sum(x => x.Count))
            .Take(topLocations)
            .Select(g => g.Key)
            .ToList();

        var series = new List<StackedBarSeries>();
        foreach (var (name, values) in topEmp)
        {
            var padded = new Dictionary<string, double>();
            foreach (var loc in categories)
                padded[loc] = values.TryGetValue(loc, out var v) ? v : 0;
            series.Add(new StackedBarSeries { Label = name, Values = padded });
        }

        return (series, categories);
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
