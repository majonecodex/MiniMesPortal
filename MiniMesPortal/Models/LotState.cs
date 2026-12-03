using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("lot_states")]
public class LotState
{
    [Key]
    [Column("lot_id")]
    public int LotId { get; set; }

    [Column("serial_number")]
    [MaxLength(50)]
    public string SerialNumber { get; set; } = string.Empty;

    [Column("wo_id")]
    public int? WoId { get; set; }

    [Column("current_station_id")]
    public int? CurrentStationId { get; set; }

    [Column("entry_time")]
    public DateTime EntryTime { get; set; } = DateTime.UtcNow;

    [Column("exit_time")]
    public DateTime? ExitTime { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("status")]
    [MaxLength(20)]
    public string Status { get; set; } = "InQueue";

    [ForeignKey(nameof(WoId))]
    public WorkOrder? WorkOrder { get; set; }

    [ForeignKey(nameof(CurrentStationId))]
    public Station? CurrentStation { get; set; }

    public ICollection<ProductionEvent> ProductionEvents { get; set; } = new List<ProductionEvent>();
}