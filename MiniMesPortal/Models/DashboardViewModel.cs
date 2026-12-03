namespace MiniMesPortal.Models;

public class StationOeeCard
{
    public int StationId { get; set; }
    public string StationCode { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public double Availability { get; set; }
    public double Performance { get; set; }
    public double Quality { get; set; }
    public double OeeScore { get; set; }
    public int GoodUnits { get; set; }
    public int ScrapUnits { get; set; }
    public int DowntimeEvents { get; set; }
    public DateTime? LastCalculatedAt { get; set; }
}

public class DashboardViewModel
{
    public List<StationOeeCard> StationCards { get; set; } = new();
    public List<ProductionEvent> RecentEvents { get; set; } = new();
    public string InboundFolder { get; set; } = @"C:\FactoryData\InboundLogs";
}