using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Models;
using MiniMesPortal.Services;

namespace MiniMesPortal.Controllers;

public class TraceabilityViewModel
{
    public List<WorkOrder> WorkOrders { get; set; } = new();
    public List<Station> Stations { get; set; } = new();
    public List<DefectCode> DefectCodes { get; set; } = new();
    public List<LotState> Lots { get; set; } = new();
    public List<ProductionEvent> LotEvents { get; set; } = new();
    public string? FilterSerial { get; set; }
    public string? StatusMessage { get; set; }
    public bool IsSuccess { get; set; }
}

public class TraceabilityController : Controller
{
    private readonly MesDbContext _dbContext;
    private readonly LotTraceabilityService _traceabilityService;

    public TraceabilityController(MesDbContext dbContext, LotTraceabilityService traceabilityService)
    {
        _dbContext = dbContext;
        _traceabilityService = traceabilityService;
    }

    public async Task<IActionResult> Index(string? serial, CancellationToken ct)
    {
        if (TempData["StatusMessage"] is string msg)
        {
            ViewBag.StatusMessage = msg;
            ViewBag.IsSuccess = TempData["IsSuccess"] as bool? ?? false;
        }

        var vm = await BuildViewModelAsync(serial, ct);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartLot(string serialNumber, int woId, CancellationToken ct)
    {
        var result = await _traceabilityService.StartLotAsync(serialNumber, woId, ct);
        TempData["StatusMessage"] = result.Message;
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Index), new { serial = serialNumber });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdvanceLot(
        string serialNumber,
        int targetStationId,
        bool passedQc,
        string? defectCodeValue,
        CancellationToken ct)
    {
        var result = await _traceabilityService.MoveLotToStationAsync(
            serialNumber, targetStationId, passedQc, defectCodeValue, ct);
        TempData["StatusMessage"] = result.Message;
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Index), new { serial = serialNumber });
    }

    private async Task<TraceabilityViewModel> BuildViewModelAsync(string? serial, CancellationToken ct)
    {
        var workOrders = await _dbContext.WorkOrders.AsNoTracking().OrderByDescending(w => w.WoId).ToListAsync(ct);
        var stations = await _dbContext.Stations.AsNoTracking().OrderBy(s => s.StationId).ToListAsync(ct);
        var defects = await _dbContext.DefectCodes.AsNoTracking().OrderBy(d => d.DefectCodeValue).ToListAsync(ct);

        var lotsQuery = _dbContext.LotStates
            .AsNoTracking()
            .Include(l => l.WorkOrder)
            .Include(l => l.CurrentStation)
            .OrderByDescending(l => l.LotId)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(serial))
        {
            var s = serial.Trim().ToUpperInvariant();
            lotsQuery = lotsQuery.Where(l => l.SerialNumber.Contains(s));
        }

        var lots = await lotsQuery.Take(25).ToListAsync(ct);

        var lotEvents = await _dbContext.ProductionEvents
            .AsNoTracking()
            .Include(e => e.Station)
            .Include(e => e.LotState)
            .Include(e => e.DefectCode)
            .Where(e => e.LotId != null)
            .OrderByDescending(e => e.EventTime)
            .Take(25)
            .ToListAsync(ct);

        return new TraceabilityViewModel
        {
            WorkOrders = workOrders,
            Stations = stations,
            DefectCodes = defects,
            Lots = lots,
            LotEvents = lotEvents,
            FilterSerial = serial
        };
    }
}