using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("production_events")]
public class ProductionEvent
{
    [Key]
    [Column("event_id")]
    public long EventId { get; set; }

    [Column("lot_id")]
    public int? LotId { get; set; }

    [Column("station_id")]
    public int? StationId { get; set; }

    [Column("event_type")]
    [MaxLength(20)]
    public string EventType { get; set; } = string.Empty;

    [Column("event_time")]
    public DateTime EventTime { get; set; } = DateTime.UtcNow;

    [Column("good_count")]
    public int GoodCount { get; set; }

    [Column("scrap_count")]
    public int ScrapCount { get; set; }

    [Column("defect_id_ref")]
    public int? DefectIdRef { get; set; }

    [Column("downtime_reason_code")]
    [MaxLength(50)]
    public string? DowntimeReasonCode { get; set; }

    [ForeignKey(nameof(LotId))]
    public LotState? LotState { get; set; }

    [ForeignKey(nameof(StationId))]
    public Station? Station { get; set; }

    [ForeignKey(nameof(DefectIdRef))]
    public DefectCode? DefectCode { get; set; }
}