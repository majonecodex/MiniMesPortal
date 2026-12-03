using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Models;

namespace MiniMesPortal.Services;

public class MachineSimulatorBackgroundService : BackgroundService
{
    private readonly ILogger<MachineSimulatorBackgroundService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly Random _rng = new();

    public MachineSimulatorBackgroundService(
        ILogger<MachineSimulatorBackgroundService> logger,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("MachineSimulator:Enabled", true);
        var intervalSeconds = Math.Max(2, _configuration.GetValue("MachineSimulator:IntervalSeconds", 5));
        var inboundFolder = _configuration.GetValue<string>("MachineSimulator:InboundFolder")
                            ?? @"C:\FactoryData\InboundLogs";

        if (!enabled)
        {
            _logger.LogInformation("MachineSimulatorBackgroundService is disabled in configuration.");
            return;
        }

        Directory.CreateDirectory(inboundFolder);
        _logger.LogInformation(
            "MachineSimulatorBackgroundService started (Interval: {Interval}s, Target: {Folder})",
            intervalSeconds,
            inboundFolder);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await WriteSimulatedLogAsync(inboundFolder, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating simulated machine log.");
            }
        }
    }

    private async Task WriteSimulatedLogAsync(string inboundFolder, CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MesDbContext>();

        var stations = await dbContext.Stations
            .AsNoTracking()
            .OrderBy(s => s.StationId)
            .ToListAsync(stoppingToken);

        if (stations.Count == 0)
        {
            return;
        }

        var station = stations[_rng.Next(stations.Count)];
        var activeLotId = await dbContext.LotStates
            .AsNoTracking()
            .Where(l => l.IsActive && l.CurrentStationId == station.StationId)
            .Select(l => (int?)l.LotId)
            .FirstOrDefaultAsync(stoppingToken);

        var roll = _rng.Next(100);
        MachineLogEntry payload;

        if (roll < 12)
        {
            // Simulated minor downtime / error event
            var reasons = new[] { "FEEDER_JAM", "TEMP_DRIFT", "VISION_TIMEOUT", "PICK_MISS" };
            payload = new MachineLogEntry
            {
                LotId = activeLotId,
                StationId = station.StationId,
                EventType = "Error",
                GoodCount = _rng.Next(0, 4),
                ScrapCount = _rng.Next(1, 3),
                DefectIdRef = _rng.Next(1, 4),
                DowntimeReasonCode = reasons[_rng.Next(reasons.Length)]
            };
        }
        else if (roll < 30)
        {
            // Normal cycle with minor scrap
            var scrap = _rng.Next(1, 3);
            payload = new MachineLogEntry
            {
                LotId = activeLotId,
                StationId = station.StationId,
                EventType = "CycleEnd",
                GoodCount = _rng.Next(15, 35),
                ScrapCount = scrap,
                DefectIdRef = _rng.Next(1, 4),
                DowntimeReasonCode = null
            };
        }
        else
        {
            // Clean production cycle
            payload = new MachineLogEntry
            {
                LotId = activeLotId,
                StationId = station.StationId,
                EventType = "CycleEnd",
                GoodCount = _rng.Next(20, 40),
                ScrapCount = 0,
                DefectIdRef = null,
                DowntimeReasonCode = null
            };
        }

        var fileName = $"sim_{station.StationCode}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{_rng.Next(100, 999)}.json";
        var tempPath = Path.Combine(inboundFolder, fileName + ".tmp");
        var finalPath = Path.Combine(inboundFolder, fileName);

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(tempPath, json, stoppingToken);

        // Atomic rename so LogFileIngestionService never reads a half-written file
        File.Move(tempPath, finalPath, overwrite: true);

        _logger.LogDebug("Simulator dropped {FileName} for {StationCode}", fileName, station.StationCode);
    }
}