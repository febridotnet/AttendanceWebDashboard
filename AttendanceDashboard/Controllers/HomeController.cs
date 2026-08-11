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

    public IActionResult Index(DateOnly? dateFrom, DateOnly? dateTo, string? location, string? employee)
    {
        var vm = _attendanceService.GetDashboard(new DashboardFilter
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            Location = location,
            Employee = employee
        });
        return View(vm);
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
