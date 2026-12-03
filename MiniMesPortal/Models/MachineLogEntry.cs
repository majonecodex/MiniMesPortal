namespace MiniMesPortal.Models;

public class MachineLogEntry
{
    public int? LotId { get; set; }
    public int StationId { get; set; }
    public string EventType { get; set; } = "CycleEnd";
    public int GoodCount { get; set; }
    public int ScrapCount { get; set; }
    public int? DefectIdRef { get; set; }
    public string? DowntimeReasonCode { get; set; }
}