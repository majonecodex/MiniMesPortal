using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Models;

namespace MiniMesPortal.Services;

public record LotActionResult(bool Success, string Message, LotState? Lot = null);

public class LotTraceabilityService
{
    // Expected station flow order by station_code
    private static readonly string[] StationSequence = ["SMT-01", "RFL-01", "AOI-01", "TST-01"];

    private readonly MesDbContext _dbContext;

    public LotTraceabilityService(MesDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<LotActionResult> StartLotAsync(string serialNumber, int woId, CancellationToken ct = default)
    {
        serialNumber = serialNumber.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(serialNumber))
            return new LotActionResult(false, "Serial number is required.");

        var exists = await _dbContext.LotStates
            .AnyAsync(l => l.SerialNumber == serialNumber, ct);
        if (exists)
            return new LotActionResult(false, $"Serial '{serialNumber}' already exists in lot_states.");

        var wo = await _dbContext.WorkOrders.FirstOrDefaultAsync(w => w.WoId == woId, ct);
        if (wo is null)
            return new LotActionResult(false, $"Work Order #{woId} not found.");

        var firstStation = await _dbContext.Stations
            .FirstOrDefaultAsync(s => s.StationCode == StationSequence[0], ct);
        if (firstStation is null)
            return new LotActionResult(false, $"Initial station '{StationSequence[0]}' not found in stations table.");

        var lot = new LotState
        {
            SerialNumber = serialNumber,
            WoId = wo.WoId,
            CurrentStationId = firstStation.StationId,
            EntryTime = DateTime.UtcNow,
            IsActive = true,
            Status = "InQueue"
        };

        if (wo.Status == "Planned")
            wo.Status = "InProgress";

        _dbContext.LotStates.Add(lot);
        await _dbContext.SaveChangesAsync(ct);

        return new LotActionResult(true, $"Lot '{serialNumber}' started at {firstStation.StationCode}.", lot);
    }

    public async Task<LotActionResult> MoveLotToStationAsync(
        string serialNumber,
        int targetStationId,
        bool passedQc,
        string? defectCodeValue = null,
        CancellationToken ct = default)
    {
        serialNumber = serialNumber.Trim().ToUpperInvariant();

        var lot = await _dbContext.LotStates
            .Include(l => l.CurrentStation)
            .FirstOrDefaultAsync(l => l.SerialNumber == serialNumber, ct);

        if (lot is null)
            return new LotActionResult(false, $"Lot '{serialNumber}' not found.");

        if (!lot.IsActive || lot.Status is "Failed" or "Completed")
            return new LotActionResult(false, $"Lot '{serialNumber}' is currently '{lot.Status}' (Active={lot.IsActive}) and cannot move.");

        var targetStation = await _dbContext.Stations
            .FirstOrDefaultAsync(s => s.StationId == targetStationId, ct);
        if (targetStation is null)
            return new LotActionResult(false, $"Target station #{targetStationId} not found.");

        var currentCode = lot.CurrentStation?.StationCode ?? string.Empty;
        var currentIndex = Array.IndexOf(StationSequence, currentCode);
        var targetIndex = Array.IndexOf(StationSequence, targetStation.StationCode);

        if (currentIndex < 0 || targetIndex < 0)
            return new LotActionResult(false, "Station code is not configured in the routing sequence.");

        // Enforce strict sequential step-by-step progression (no skipping stations or jumping backward)
        var isValidTransition = passedQc
    ? targetIndex == currentIndex + 1
    : targetIndex == currentIndex;

        if (!isValidTransition)
        {
            var expectedNext = passedQc
                ? (currentIndex + 1 < StationSequence.Length ? StationSequence[currentIndex + 1] : "Completed")
                : currentCode;
            return new LotActionResult(
                false,
                $"Invalid route transition for '{serialNumber}': currently at {currentCode}, cannot move to {targetStation.StationCode} (expected next: {expectedNext}).");
        }

        if (!passedQc)
        {
            int? defectId = null;
            if (!string.IsNullOrWhiteSpace(defectCodeValue))
            {
                var defect = await _dbContext.DefectCodes
                    .FirstOrDefaultAsync(d => d.DefectCodeValue == defectCodeValue.Trim(), ct);
                defectId = defect?.DefectId;
            }

            lot.Status = "Failed";
            lot.IsActive = false;
            lot.ExitTime = DateTime.UtcNow;

            _dbContext.ProductionEvents.Add(new ProductionEvent
            {
                LotId = lot.LotId,
                StationId = targetStation.StationId,
                EventType = "Error",
                EventTime = DateTime.UtcNow,
                GoodCount = 0,
                ScrapCount = 1,
                DefectIdRef = defectId,
                DowntimeReasonCode = string.IsNullOrWhiteSpace(defectCodeValue) ? "QC_FAIL" : $"QC_FAIL_{defectCodeValue.Trim()}"
            });

            await _dbContext.SaveChangesAsync(ct);
            return new LotActionResult(false, $"Lot '{serialNumber}' FAILED QC at {targetStation.StationCode} and was placed on hold/scrap.", lot);
        }

        // Passed QC: record cycle event and advance station
        _dbContext.ProductionEvents.Add(new ProductionEvent
        {
            LotId = lot.LotId,
            StationId = targetStation.StationId,
            EventType = "CycleEnd",
            EventTime = DateTime.UtcNow,
            GoodCount = 1,
            ScrapCount = 0
        });

        lot.CurrentStationId = targetStation.StationId;
        lot.EntryTime = DateTime.UtcNow;

        if (targetIndex == StationSequence.Length - 1)
        {
            lot.Status = "Completed";
            lot.ExitTime = DateTime.UtcNow;
            lot.IsActive = false;
        }
        else
        {
            lot.Status = "InQueue";
        }

        await _dbContext.SaveChangesAsync(ct);
        return new LotActionResult(true, $"Lot '{serialNumber}' moved to {targetStation.StationCode} (Status: {lot.Status}).", lot);
    }
}