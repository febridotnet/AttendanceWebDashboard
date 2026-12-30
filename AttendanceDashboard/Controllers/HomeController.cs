using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using AttendanceDashboard.Models;
using AttendanceDashboard.Services;

namespace AttendanceDashboard.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly AttendanceService _attendanceService;
    private readonly FirstWarningDocumentService _firstWarningDocumentService;
    private readonly FirstWarningBatchGenerationService _firstWarningBatchGenerationService;
    private readonly FirstWarningGenerationJobStore _firstWarningGenerationJobs;

    public HomeController(
        ILogger<HomeController> logger,
        AttendanceService attendanceService,
        FirstWarningDocumentService firstWarningDocumentService,
        FirstWarningBatchGenerationService firstWarningBatchGenerationService,
        FirstWarningGenerationJobStore firstWarningGenerationJobs)
    {
        _logger = logger;
        _attendanceService = attendanceService;
        _firstWarningDocumentService = firstWarningDocumentService;
        _firstWarningBatchGenerationService = firstWarningBatchGenerationService;
        _firstWarningGenerationJobs = firstWarningGenerationJobs;
    }

    public IActionResult Index(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? position, string? organization, string? division)
    {
        var today = DateOnly.FromDateTime(DateTime.Today.AddDays(-2));
        var vm = _attendanceService.GetDashboard(new DashboardFilter
        {
            DateFrom = dateFrom ?? today,
            DateTo = dateTo ?? today,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        });
        return View(vm);
    }

    public IActionResult ExportLocationSummary(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? position, string? organization, string? division)
    {
        var vm = _attendanceService.GetDashboard(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        });

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.Worksheets.Add("Location Summary");

        ws.Cell(1, 1).Value = "Location";
        ws.Cell(1, 2).Value = "Employees";
        ws.Cell(1, 3).Value = "Absence Days";
        //ws.Cell(1, 4).Value = "Records";

        int row = 2;
        foreach (var loc in vm.TopLocations)
        {
            ws.Cell(row, 1).Value = loc.LocationName;
            ws.Cell(row, 2).Value = loc.Employees;
            ws.Cell(row, 3).Value = loc.AbsenceDays;
            //ws.Cell(row, 4).Value = loc.Records;
            row++;
        }

        ws.Cell(row, 1).Value = "Total";
        ws.Cell(row, 2).FormulaA1 = $"SUM(B2:B{row - 1})";
        ws.Cell(row, 3).FormulaA1 = $"SUM(C2:C{row - 1})";
        //ws.Cell(row, 4).FormulaA1 = $"SUM(D2:D{row - 1})";
        ws.Range(row, 1, row, 4).Style.Font.Bold = true;

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"LocationSummary-{DateTime.Now:yyyyMMdd-HHmmss}.xlsx");
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    public IActionResult NotificationReport(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? position, string? organization, string? division)
    {
        var vm = _attendanceService.GetNotificationReport(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        });
        return View(vm);
    }

    public IActionResult AttendanceReport(int? month, int? year, string? status, string? employeeType)
    {
        var now = DateTime.Now;
        ViewBag.Month = month ?? now.Month;
        ViewBag.Year = year ?? now.Year;
        ViewBag.Status = status ?? "all";
        ViewBag.EmployeeType = employeeType ?? "all";
        return View();
    }

    [HttpPost]
    public IActionResult AttendanceReportData(
        int draw,
        int start,
        int length,
        [FromForm(Name = "search[value]")] string? search,
        [FromForm(Name = "order[0][column]")] int orderColumn,
        [FromForm(Name = "order[0][dir]")] string? orderDir,
        int month,
        int year,
        string? status,
        string? employeeType)
    {
        var result = _attendanceService.GetAttendanceReportData(
            draw, start, length, search, orderColumn, orderDir, month, year, status, employeeType);
        return Json(result);
    }

    [HttpPost]
    public IActionResult GenerateFirstWarning(string? recordKey)
    {
        if (string.IsNullOrWhiteSpace(recordKey))
            return BadRequest(new { error = "An attendance record is required." });

        var record = _attendanceService.GetFirstWarningReportRecord(recordKey);
        if (record is null)
            return NotFound(new { error = "The attendance record was not found." });
        if (!record.FirstFiveDayAbsenceDate.HasValue || record.FirstWarningSent)
            return Conflict(new { error = "A first warning can only be generated for unchecked records with five consecutive absence days." });

        var document = _firstWarningDocumentService.Generate(
            record.EmployeeName,
            record.FirstFiveDayAbsenceDate.Value,
            record.LocationName);
        if (!_attendanceService.MarkFirstWarningGenerated(recordKey))
            return Conflict(new { error = "The first warning has already been generated or the record is no longer eligible." });

        return File(
            document.Content,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            document.FileName);
    }

    [HttpPost]
    public IActionResult GenerateFirstWarnings(int month, int year, string? employeeType)
    {
        return Accepted(new { jobId = _firstWarningBatchGenerationService.Start(month, year, employeeType) });
    }

    [HttpGet]
    public IActionResult FirstWarningGenerationStatus(Guid jobId)
    {
        var status = _firstWarningGenerationJobs.GetStatus(jobId);
        return status is null ? NotFound() : Json(status);
    }

    [HttpGet]
    public IActionResult DownloadFirstWarningZip(Guid jobId)
    {
        var status = _firstWarningGenerationJobs.GetStatus(jobId);
        if (status is null)
            return NotFound(new { error = "The generation job was not found." });
        if (status.Error is not null)
            return Conflict(new { error = status.Error });
        if (!status.Completed)
            return Conflict(new { error = "The ZIP file is not ready yet." });

        var file = _firstWarningGenerationJobs.GetFile(jobId);
        return file is null
            ? NotFound(new { error = "The generated ZIP file is no longer available." })
            : File(file.Content, "application/zip", file.FileName);
    }

    public IActionResult ExportAttendanceReport(int month, int year, string? status, string? employeeType)
    {
        var rows = _attendanceService.GetAttendanceReportExport(month, year, status, employeeType);

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.Worksheets.Add("Attendance Report");
        ws.Cell(1, 1).Value = "Employee Name";
        ws.Cell(1, 2).Value = "Detail Date";
        ws.Cell(1, 3).Value = "Email Status";
        ws.Cell(1, 4).Value = "Action";

        int row = 2;
        foreach (var item in rows)
        {
            ws.Cell(row, 1).Value = item.EmployeeName;
            ws.Cell(row, 2).Value = item.DetailDate;
            ws.Cell(row, 3).Value = item.IsEmailSent ? "Checked" : "Unchecked";
            ws.Cell(row, 4).Value = item.IsEmailSent ? "Checked" : "Unchecked";
            row++;
        }

        ws.Range(1, 1, 1, 4).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"AttendanceReport-{year}-{month:00}.xlsx");
    }

    public IActionResult EmployeeNotifDetail(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? position, string? organization, string? division, string? notifType)
    {
        var filter = new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        };

        ViewBag.NotifType = notifType ?? "first";
        var vm = _attendanceService.GetEmployeeNotifDetail(filter, notifType ?? "first");
        return View(vm);
    }

    public IActionResult EmployeeAbsenceDetail(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? empName, string? unit, string? position, string? organization, string? division)
    {
        var filter = new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        };

        var vm = _attendanceService.GetEmployeeAbsenceDetail(filter, empName ?? "");
        return View(vm);
    }

    public IActionResult EmployeeList(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? unit, string? position, string? organization, string? division, int page = 1)
    {
        var vm = _attendanceService.GetEmployeeList(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        }, page, 10);
        return View(vm);
    }

    public IActionResult ExportEmployeeList(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? unit, string? position, string? organization, string? division)
    {
        var vm = _attendanceService.GetEmployeeList(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        }, 1, int.MaxValue);

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.Worksheets.Add("Employee List");

        string dateLabel;
        if (dateFrom.HasValue && dateTo.HasValue)
            dateLabel = dateFrom.Value == dateTo.Value
                ? dateFrom.Value.ToString("dd MMM yyyy")
                : dateFrom.Value.ToString("dd MMM yyyy") + " - " + dateTo.Value.ToString("dd MMM yyyy");
        else if (dateFrom.HasValue)
            dateLabel = dateFrom.Value.ToString("dd MMM yyyy") + " onwards";
        else if (dateTo.HasValue)
            dateLabel = "until " + dateTo.Value.ToString("dd MMM yyyy");
        else
            dateLabel = "All dates";

        ws.Cell(1, 1).Value = $"List Absence Employee on {dateLabel}";
        ws.Range(1, 1, 1, 9).Merge();
        ws.Range(1, 1, 1, 9).Style.Font.Bold = true;
        ws.Range(1, 1, 1, 9).Style.Font.FontSize = 14;
        ws.Range(1, 1, 1, 9).Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

        ws.Cell(3, 1).Value = "#";
        ws.Cell(3, 2).Value = "NIK";
        ws.Cell(3, 3).Value = "Employee Name";
        ws.Cell(3, 4).Value = "Location";
        ws.Cell(3, 5).Value = "Unit";
        ws.Cell(3, 6).Value = "Position";
        ws.Cell(3, 7).Value = "Organization";
        ws.Cell(3, 8).Value = "Division";
        ws.Cell(3, 9).Value = "Absence Days";

        int row = 4;
        foreach (var (item, idx) in vm.Items.Select((item, idx) => (item, idx)))
        {
            ws.Cell(row, 1).Value = idx + 1;
            ws.Cell(row, 2).Value = item.Nik ?? "";
            ws.Cell(row, 3).Value = item.EmpName;
            ws.Cell(row, 4).Value = item.LocationName;
            ws.Cell(row, 5).Value = item.Unit ?? "";
            ws.Cell(row, 6).Value = item.Position ?? "";
            ws.Cell(row, 7).Value = item.Organization ?? "";
            ws.Cell(row, 8).Value = item.Division ?? "";
            ws.Cell(row, 9).Value = item.TotalAbsenceDays;
            row++;
        }

        ws.Range(3, 1, 3, 9).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"EmployeeList-{DateTime.Now:yyyyMMdd-HHmmss}.xlsx");
    }

    public IActionResult ExportNotificationReport(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? position, string? organization, string? division)
    {
        var vm = _attendanceService.GetNotificationReport(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Position = position,
            Organization = organization,
            Division = division
        });

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.Worksheets.Add("Notification Report");

        ws.Cell(1, 1).Value = "Panggilan I";
        ws.Cell(1, 2).Value = "Panggilan II";
        ws.Cell(1, 3).Value = "Diskualifikasi";

        ws.Cell(2, 1).Value = vm.PanggilanI;
        ws.Cell(2, 2).Value = vm.PanggilanII;
        ws.Cell(2, 3).Value = vm.Diskualifikasi;

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return File(ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"NotificationReport-{DateTime.Now:yyyyMMdd-HHmmss}.xlsx");
    }
}
