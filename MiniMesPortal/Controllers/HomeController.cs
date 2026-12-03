using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MiniMesPortal.Models;
using MiniMesPortal.Services;

namespace MiniMesPortal.Controllers;

public class HomeController : Controller
{
    private readonly MesTelemetryBroadcaster _broadcaster;

    public HomeController(MesTelemetryBroadcaster broadcaster)
    {
        _broadcaster = broadcaster;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var snapshot = await _broadcaster.BuildSnapshotAsync(cancellationToken);
        ViewBag.InitialSnapshotJson = JsonSerializer.Serialize(snapshot);

        var vm = new DashboardViewModel
        {
            StationCards = snapshot.Stations
        };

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