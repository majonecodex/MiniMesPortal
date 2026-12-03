using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("oee_records")]
public class OeeRecord
{
    [Key]
    [Column("oee_record_id")]
    public long OeeRecordId { get; set; }

    [Column("station_id")]
    public int StationId { get; set; }

    [Column("window_start")]
    public DateTime WindowStart { get; set; }

    [Column("window_end")]
    public DateTime WindowEnd { get; set; }

    [Column("availability")]
    public double Availability { get; set; }

    [Column("performance")]
    public double Performance { get; set; }

    [Column("quality")]
    public double Quality { get; set; }

    [Column("oee_score")]
    public double OeeScore { get; set; }

    [Column("good_units")]
    public int GoodUnits { get; set; }

    [Column("scrap_units")]
    public int ScrapUnits { get; set; }

    [Column("downtime_events")]
    public int DowntimeEvents { get; set; }

    [Column("calculated_at")]
    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(StationId))]
    public Station? Station { get; set; }
}