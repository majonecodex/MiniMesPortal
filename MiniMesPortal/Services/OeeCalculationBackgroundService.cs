using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Models;

namespace MiniMesPortal.Services;

public class OeeCalculationBackgroundService : BackgroundService
{
    private readonly ILogger<OeeCalculationBackgroundService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MesTelemetryBroadcaster _broadcaster;

    // Tunable shop-floor baseline parameters (can be moved to appsettings.json later)
    private const double ScheduledMinutesInWindow = 60.0;
    private const double PlannedDowntimeMinutes = 5.0;
    private const double IdealUnitsPerMinute = 20.0;

    public OeeCalculationBackgroundService(
        ILogger<OeeCalculationBackgroundService> logger,
        IServiceScopeFactory scopeFactory,
        MesTelemetryBroadcaster broadcaster)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _broadcaster = broadcaster;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OeeCalculationBackgroundService started.");

        // Run an initial calculation shortly after startup, then every 15 seconds
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));

        await CalculateAndPersistOeeAsync(stoppingToken);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await CalculateAndPersistOeeAsync(stoppingToken);
        }
    }

    private async Task CalculateAndPersistOeeAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MesDbContext>();

        var windowEnd = DateTime.UtcNow;
        var windowStart = windowEnd.AddHours(-1);

        var stations = await dbContext.Stations
            .AsNoTracking()
            .ToListAsync(stoppingToken);

        if (stations.Count == 0)
        {
            return;
        }

        var eventSummaries = await dbContext.ProductionEvents
            .AsNoTracking()
            .Where(e => e.StationId != null && e.EventTime >= windowStart && e.EventTime <= windowEnd)
            .GroupBy(e => e.StationId!.Value)
            .Select(g => new
            {
                StationId = g.Key,
                GoodUnits = g.Sum(e => e.GoodCount),
                ScrapUnits = g.Sum(e => e.ScrapCount),
                DowntimeEvents = g.Count(e =>
                    e.EventType == "Error" ||
                    e.EventType == "Idle" ||
                    e.DowntimeReasonCode != null)
            })
            .ToDictionaryAsync(x => x.StationId, stoppingToken);

        var plannedOperatingMinutes = Math.Max(1.0, ScheduledMinutesInWindow - PlannedDowntimeMinutes);

        foreach (var station in stations)
        {
            eventSummaries.TryGetValue(station.StationId, out var summary);

            var goodUnits = summary?.GoodUnits ?? 0;
            var scrapUnits = summary?.ScrapUnits ?? 0;
            var downtimeEvents = summary?.DowntimeEvents ?? 0;
            var totalUnits = goodUnits + scrapUnits;

            // Penalize run time slightly per recorded downtime/error event in the window
            var estimatedDowntimeMinutes = Math.Min(plannedOperatingMinutes * 0.8, downtimeEvents * 2.0);
            var actualRunMinutes = Math.Max(0.1, plannedOperatingMinutes - estimatedDowntimeMinutes);

            var availability = Math.Clamp(actualRunMinutes / plannedOperatingMinutes, 0.0, 1.0);

            var performance = totalUnits > 0
                ? Math.Clamp((totalUnits / actualRunMinutes) / IdealUnitsPerMinute, 0.0, 1.0)
                : 0.0;

            var quality = totalUnits > 0
                ? Math.Clamp((double)goodUnits / totalUnits, 0.0, 1.0)
                : 0.0;

            var oeeScore = Math.Clamp(availability * performance * quality, 0.0, 1.0);

            var record = new OeeRecord
            {
                StationId = station.StationId,
                WindowStart = windowStart,
                WindowEnd = windowEnd,
                Availability = Math.Round(availability, 4),
                Performance = Math.Round(performance, 4),
                Quality = Math.Round(quality, 4),
                OeeScore = Math.Round(oeeScore, 4),
                GoodUnits = goodUnits,
                ScrapUnits = scrapUnits,
                DowntimeEvents = downtimeEvents,
                CalculatedAt = DateTime.UtcNow
            };

            dbContext.OeeRecords.Add(record);

            _logger.LogInformation(
                "Station {StationCode} (ID {StationId}) | OEE: {Oee:P1} (A:{Avail:P1}, P:{Perf:P1}, Q:{Qual:P1}) | Good:{Good} Scrap:{Scrap} DowntimeEvents:{Downtime}",
                station.StationCode,
                station.StationId,
                oeeScore,
                availability,
                performance,
                quality,
                goodUnits,
                scrapUnits,
                downtimeEvents);
        }

        await dbContext.SaveChangesAsync(stoppingToken);
        await _broadcaster.BroadcastSnapshotAsync(stoppingToken);
    }
}