using System.Text.Json;
using MiniMesPortal.Data;
using MiniMesPortal.Models;

namespace MiniMesPortal.Services;

public class LogFileIngestionService : BackgroundService
{
    private readonly ILogger<LogFileIngestionService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly string _watchFolder = @"C:\FactoryData\InboundLogs";
    private readonly string _archiveFolder = @"C:\FactoryData\Archive";
    private readonly string _errorFolder = @"C:\FactoryData\Error";

    public LogFileIngestionService(
        ILogger<LogFileIngestionService> logger,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;

        Directory.CreateDirectory(_watchFolder);
        Directory.CreateDirectory(_archiveFolder);
        Directory.CreateDirectory(_errorFolder);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("LogFileIngestionService watching {WatchFolder}", _watchFolder);

        // Process any files already sitting in the folder on startup
        foreach (var existingFile in Directory.GetFiles(_watchFolder, "*.json"))
        {
            await ProcessFileAsync(existingFile, stoppingToken);
        }

        using var watcher = new FileSystemWatcher(_watchFolder)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
            IncludeSubdirectories = false,
            EnableRaisingEvents = true
        };

        async Task HandleJsonPathAsync(string fullPath)
        {
            if (!fullPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                await ProcessFileAsync(fullPath, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error processing {File}", fullPath);
            }
        }

        watcher.Created += async (_, e) => await HandleJsonPathAsync(e.FullPath);
        watcher.Renamed += async (_, e) => await HandleJsonPathAsync(e.FullPath);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

                foreach (var pendingFile in Directory.GetFiles(_watchFolder, "*.json"))
                {
                    await ProcessFileAsync(pendingFile, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("LogFileIngestionService stopping.");
        }
    }

    private async Task ProcessFileAsync(string filePath, CancellationToken stoppingToken)
    {
        // Brief pause so the writer finishes flushing the file before we read/move it
        await Task.Delay(300, stoppingToken);

        if (!File.Exists(filePath))
        {
            return;
        }

        var fileName = Path.GetFileName(filePath);
        _logger.LogInformation("Ingesting machine log file: {FileName}", fileName);

        try
        {
            var json = await File.ReadAllTextAsync(filePath, stoppingToken);
            var entry = JsonSerializer.Deserialize<MachineLogEntry>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (entry is null || entry.StationId <= 0)
            {
                throw new InvalidDataException("Invalid or missing stationId in machine log JSON.");
            }

            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MesDbContext>();

            var productionEvent = new ProductionEvent
            {
                LotId = entry.LotId,
                StationId = entry.StationId,
                EventType = string.IsNullOrWhiteSpace(entry.EventType) ? "CycleEnd" : entry.EventType,
                EventTime = DateTime.UtcNow,
                GoodCount = entry.GoodCount,
                ScrapCount = entry.ScrapCount,
                DefectIdRef = entry.DefectIdRef,
                DowntimeReasonCode = entry.DowntimeReasonCode
            };

            dbContext.ProductionEvents.Add(productionEvent);
            await dbContext.SaveChangesAsync(stoppingToken);

            var archivedName = $"{Path.GetFileNameWithoutExtension(fileName)}_{DateTime.UtcNow:yyyyMMddHHmmssfff}{Path.GetExtension(fileName)}";
            File.Move(filePath, Path.Combine(_archiveFolder, archivedName), overwrite: true);

            _logger.LogInformation("Saved EventId {EventId} and archived {FileName}", productionEvent.EventId, archivedName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to ingest {FileName}; moving to error folder.", fileName);

            try
            {
                if (File.Exists(filePath))
                {
                    var errorName = $"{Path.GetFileNameWithoutExtension(fileName)}_{DateTime.UtcNow:yyyyMMddHHmmssfff}{Path.GetExtension(fileName)}";
                    File.Move(filePath, Path.Combine(_errorFolder, errorName), overwrite: true);
                }
            }
            catch (Exception moveEx)
            {
                _logger.LogError(moveEx, "Failed moving {FileName} to error folder.", fileName);
            }
        }
    }
}