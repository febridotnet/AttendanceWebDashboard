using ClosedXML.Excel;

var excelPath = args.Length > 0 ? args[0] : @"C:\Users\Febri.nugraha\Downloads\DailyAttendance.xlsx";
var connectionString = args.Length > 1
    ? args[1]
    : @"Server=(localdb)\MSSQLLocalDB;Database=AttendanceDashboard;Integrated Security=true;TrustServerCertificate=true";
var schemaPath = args.Length > 2 ? args[2] : @"C:\Users\Febri.nugraha\OneDrive - AS Watson Group\Download\WebDashboard\AttendanceDashboard\db\schema.sql";

if (!File.Exists(excelPath))
{
    Console.Error.WriteLine($"Excel file not found: {excelPath}");
    return 1;
}

using var wb = new XLWorkbook(excelPath);
var ws = wb.Worksheets.FirstOrDefault(w => w.Name == "Sheet1")
         ?? wb.Worksheets.First();
var firstRow = ws.FirstRowUsed();
var headerRow = firstRow?.RowNumber() ?? 1;

int col(string name)
{
    for (int c = 1; c <= 30; c++)
    {
        var cell = ws.Cell(headerRow, c);
        if (!cell.IsEmpty() && string.Equals(cell.GetString().Trim(), name, StringComparison.OrdinalIgnoreCase))
            return c;
    }
    throw new InvalidOperationException($"Column '{name}' not found.");
}

int cId = col("ID");
int cEmp = col("EmpName");
int cEmail = col("Email");
int cLocId = col("LocationID");
int cLocName = col("LocationName");
int cUnit = col("Unit");
int cOrg = col("Organization");
int cDiv = col("Division");
int cMonth = col("Month");
int cYear = col("Year");
int cCount = col("Count");
int cDetail = col("DetailDate");
int cEmailSent = col("IsEmailSent");
int cFirst = col("FirstNotif");
int cFirstDate = col("FirstNotifDate");
int cSecond = col("SecondNotif");
int cSecondDate = col("SecondNotifDate");
int cThird = col("ThirdNotif");
int cThirdDate = col("ThirdNotifDate");
int cPower = col("__PowerAppsId__");

var records = new List<(string Key, string Emp, string? Email, int? LocId, string Loc,
                         string? Unit, string? Org, string? Div,
                         int Month, int Year, int Count, string? Detail,
                         bool EmailSent, int First, string? FirstDate,
                         int Second, string? SecondDate, int Third, string? ThirdDate, string? Power)>();

var lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow;
for (int r = headerRow + 1; r <= lastRow; r++)
{
    var key = ws.Cell(r, cId).GetString().Trim();
    if (string.IsNullOrEmpty(key)) continue;
    var emp = ws.Cell(r, cEmp).GetString().Trim();

    var locIdCell = ws.Cell(r, cLocId);
    int? locId = locIdCell.IsEmpty() ? null : (int?)Convert.ToInt32(locIdCell.GetDouble());

    var detail = ws.Cell(r, cDetail).GetString().Trim();
    records.Add((
        key,
        emp,
        NullIfEmpty(ws.Cell(r, cEmail).GetString()),
        locId,
        ws.Cell(r, cLocName).GetString().Trim(),
        NullIfEmpty(ws.Cell(r, cUnit).GetString()),
        NullIfEmpty(ws.Cell(r, cOrg).GetString()),
        NullIfEmpty(ws.Cell(r, cDiv).GetString()),
        (int)ws.Cell(r, cMonth).GetDouble(),
        (int)ws.Cell(r, cYear).GetDouble(),
        (int)ws.Cell(r, cCount).GetDouble(),
        NullIfEmpty(detail),
        (int)ws.Cell(r, cEmailSent).GetDouble() == 1,
        (int)ws.Cell(r, cFirst).GetDouble(),
        NullIfEmpty(ws.Cell(r, cFirstDate).GetString()),
        (int)ws.Cell(r, cSecond).GetDouble(),
        NullIfEmpty(ws.Cell(r, cSecondDate).GetString()),
        (int)ws.Cell(r, cThird).GetDouble(),
        NullIfEmpty(ws.Cell(r, cThirdDate).GetString()),
        NullIfEmpty(ws.Cell(r, cPower).GetString())
    ));
}

Console.WriteLine($"Parsed {records.Count} rows from {Path.GetFileName(excelPath)}.");

using var conn = new Microsoft.Data.SqlClient.SqlConnection(connectionString);
conn.Open();
Console.WriteLine("Connected to SQL Server.");

string schemaSql = File.ReadAllText(schemaPath);
foreach (var batch in schemaSql.Split(new[] { "\r\nGO\r\n", "\nGO\n", "\r\nGO\n" }, StringSplitOptions.RemoveEmptyEntries))
{
    if (string.IsNullOrWhiteSpace(batch)) continue;
    using var cmd = new Microsoft.Data.SqlClient.SqlCommand(batch, conn);
    cmd.ExecuteNonQuery();
}
Console.WriteLine("Schema applied.");

const string insertRecord = @"
INSERT INTO dbo.AttendanceRecords
(RecordKey, EmpName, Email, LocationID, LocationName, Unit, Organization, Division,
 [Month], [Year], AbsenceCount,
 DetailDate, IsEmailSent, FirstNotif, FirstNotifDate, SecondNotif, SecondNotifDate,
 ThirdNotif, ThirdNotifDate, PowerAppsId)
VALUES (@Key, @Emp, @Email, @LocId, @Loc, @Unit, @Org, @Div,
 @Month, @Year, @Count,
 @Detail, @EmailSent, @First, @FirstDate, @Second, @SecondDate,
 @Third, @ThirdDate, @Power)";

using var tx = conn.BeginTransaction();
int inserted = 0, skipped = 0;

foreach (var rec in records)
{
    using var cmd = new Microsoft.Data.SqlClient.SqlCommand(insertRecord, conn, tx);
    cmd.Parameters.AddWithValue("@Key", rec.Key);
    cmd.Parameters.AddWithValue("@Emp", rec.Emp);
    cmd.Parameters.AddWithValue("@Email", (object?)rec.Email ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@LocId", (object?)rec.LocId ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Loc", rec.Loc);
    cmd.Parameters.AddWithValue("@Unit", (object?)rec.Unit ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Org", (object?)rec.Org ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Div", (object?)rec.Div ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Month", rec.Month);
    cmd.Parameters.AddWithValue("@Year", rec.Year);
    cmd.Parameters.AddWithValue("@Count", rec.Count);
    cmd.Parameters.AddWithValue("@Detail", (object?)rec.Detail ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@EmailSent", rec.EmailSent);
    cmd.Parameters.AddWithValue("@First", rec.First);
    cmd.Parameters.AddWithValue("@FirstDate", (object?)rec.FirstDate ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Second", rec.Second);
    cmd.Parameters.AddWithValue("@SecondDate", (object?)rec.SecondDate ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Third", rec.Third);
    cmd.Parameters.AddWithValue("@ThirdDate", (object?)rec.ThirdDate ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@Power", (object?)rec.Power ?? DBNull.Value);
    try
    {
        cmd.ExecuteNonQuery();
        inserted++;
    }
    catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
    {
        skipped++;
    }
}
tx.Commit();
Console.WriteLine($"Inserted {inserted} attendance records ({skipped} duplicates skipped).");

const string insertDate = @"
INSERT INTO dbo.AbsenceDates (RecordKey, AbsenceDate, EmpName, LocationName, Unit, Organization, Division)
VALUES (@Key, @Date, @Emp, @Loc, @Unit, @Org, @Div)";

using var tx2 = conn.BeginTransaction();
int dateRows = 0;
foreach (var rec in records)
{
    if (string.IsNullOrEmpty(rec.Detail)) continue;
    foreach (var token in rec.Detail.Split('|', StringSplitOptions.RemoveEmptyEntries))
    {
        if (!DateTime.TryParseExact(token, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var date))
            continue;
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(insertDate, conn, tx2);
        cmd.Parameters.AddWithValue("@Key", rec.Key);
        cmd.Parameters.AddWithValue("@Date", date);
        cmd.Parameters.AddWithValue("@Emp", rec.Emp);
        cmd.Parameters.AddWithValue("@Loc", rec.Loc);
        cmd.Parameters.AddWithValue("@Unit", (object?)rec.Unit ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Org", (object?)rec.Org ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Div", (object?)rec.Div ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        dateRows++;
    }
}
tx2.Commit();
Console.WriteLine($"Inserted {dateRows} absence-date rows.");
Console.WriteLine("Import complete.");

return 0;

static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
