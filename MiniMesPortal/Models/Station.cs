using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("stations")]
public class Station
{
    [Key]
    [Column("station_id")]
    public int StationId { get; set; }

    [Column("station_name")]
    [MaxLength(50)]
    public string StationName { get; set; } = string.Empty;

    [Column("station_code")]
    [MaxLength(20)]
    public string StationCode { get; set; } = string.Empty;

    public ICollection<LotState> LotStates { get; set; } = new List<LotState>();
    public ICollection<ProductionEvent> ProductionEvents { get; set; } = new List<ProductionEvent>();
}