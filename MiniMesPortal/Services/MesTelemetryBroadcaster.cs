using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Hubs;
using MiniMesPortal.Models;

namespace MiniMesPortal.Services;

public record AndonAlertDto(
    long EventId,
    string StationCode,
    string StationName,
    string EventType,
    string Reason,
    int ScrapCount,
    DateTime EventTimeUtc);

public record TelemetrySnapshotDto(
    List<StationOeeCard> Stations,
    List<RecentEventDto> RecentEvents,
    List<AndonAlertDto> ActiveAndonAlerts,
    DateTime ServerTimeUtc);

public record RecentEventDto(
    long EventId,
    DateTime EventTimeUtc,
    string StationLabel,
    string LotSerial,
    string EventType,
    int GoodCount,
    int ScrapCount,
    string DefectLabel,
    string DowntimeReasonCode);

public class MesTelemetryBroadcaster
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<MesTelemetryHub> _hubContext;

    public MesTelemetryBroadcaster(
        IServiceScopeFactory scopeFactory,
        IHubContext<MesTelemetryHub> hubContext)
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
    }

    public async Task<TelemetrySnapshotDto> BuildSnapshotAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MesDbContext>();

        var stations = await dbContext.Stations
            .AsNoTracking()
            .OrderBy(s => s.StationId)
            .ToListAsync(ct);

        var recentOeeRecords = await dbContext.OeeRecords
            .AsNoTracking()
            .OrderByDescending(r => r.CalculatedAt)
            .ThenByDescending(r => r.OeeRecordId)
            .Take(Math.Max(20, stations.Count * 5))
            .ToListAsync(ct);

        var latestByStation = recentOeeRecords
            .GroupBy(r => r.StationId)
            .ToDictionary(g => g.Key, g => g.First());

        var cards = stations.Select(s =>
        {
            latestByStation.TryGetValue(s.StationId, out var latest);
            return new StationOeeCard
            {
                StationId = s.StationId,
                StationCode = s.StationCode,
                StationName = s.StationName,
                Availability = latest?.Availability ?? 0,
                Performance = latest?.Performance ?? 0,
                Quality = latest?.Quality ?? 0,
                OeeScore = latest?.OeeScore ?? 0,
                GoodUnits = latest?.GoodUnits ?? 0,
                ScrapUnits = latest?.ScrapUnits ?? 0,
                DowntimeEvents = latest?.DowntimeEvents ?? 0,
                LastCalculatedAt = latest?.CalculatedAt
            };
        }).ToList();

        var rawEvents = await dbContext.ProductionEvents
            .AsNoTracking()
            .Include(e => e.Station)
            .Include(e => e.LotState)
            .Include(e => e.DefectCode)
            .OrderByDescending(e => e.EventTime)
            .ThenByDescending(e => e.EventId)
            .Take(20)
            .ToListAsync(ct);

        var recentEventDtos = rawEvents.Take(15).Select(ev => new RecentEventDto(
            ev.EventId,
            ev.EventTime,
            ev.Station != null ? $"{ev.Station.StationCode} ({ev.Station.StationName})" : $"Station #{ev.StationId}",
            ev.LotState?.SerialNumber ?? "-",
            ev.EventType,
            ev.GoodCount,
            ev.ScrapCount,
            ev.DefectCode != null ? $"{ev.DefectCode.DefectCodeValue} - {ev.DefectCode.Description}" : "-",
            string.IsNullOrWhiteSpace(ev.DowntimeReasonCode) ? "-" : ev.DowntimeReasonCode
        )).ToList();

        var cutoff = DateTime.UtcNow.AddMinutes(-15);
        var alerts = rawEvents
            .Where(e => e.EventTime >= cutoff && (e.EventType == "Error" || e.DowntimeReasonCode != null || e.ScrapCount > 0))
            .GroupBy(e => e.StationId ?? 0)
            .Select(g => g.First())
            .Select(ev => new AndonAlertDto(
                ev.EventId,
                ev.Station?.StationCode ?? $"ST-{ev.StationId}",
                ev.Station?.StationName ?? "Unknown Station",
                ev.EventType,
                ev.DowntimeReasonCode ?? ev.DefectCode?.Description ?? "Scrap / Quality Alert",
                ev.ScrapCount,
                ev.EventTime))
            .ToList();

        return new TelemetrySnapshotDto(cards, recentEventDtos, alerts, DateTime.UtcNow);
    }

    public async Task BroadcastSnapshotAsync(CancellationToken ct = default)
    {
        var snapshot = await BuildSnapshotAsync(ct);
        await _hubContext.Clients.All.SendAsync("TelemetryUpdated", snapshot, ct);
    }
}