using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using AttendanceDashboard.Models;
using AttendanceDashboard.Services;

namespace AttendanceDashboard.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly AttendanceService _attendanceService;

    public HomeController(ILogger<HomeController> logger, AttendanceService attendanceService)
    {
        _logger = logger;
        _attendanceService = attendanceService;
    }

    public IActionResult Index(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? organization, string? division)
    {
        var vm = _attendanceService.GetDashboard(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
            Organization = organization,
            Division = division
        });
        return View(vm);
    }

    public IActionResult ExportLocationSummary(DateOnly? dateFrom, DateOnly? dateTo, List<string>? location, string? employee, string? unit, string? organization, string? division)
    {
        var vm = _attendanceService.GetDashboard(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location ?? new(),
            Employee = employee,
            Unit = unit,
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
}
