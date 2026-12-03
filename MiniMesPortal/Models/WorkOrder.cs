using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("work_orders")]
public class WorkOrder
{
    [Key]
    [Column("wo_id")]
    public int WoId { get; set; }

    [Column("wo_number")]
    [MaxLength(50)]
    public string WoNumber { get; set; } = string.Empty;

    [Column("part_number")]
    [MaxLength(50)]
    public string PartNumber { get; set; } = string.Empty;

    [Column("target_quantity")]
    public int TargetQuantity { get; set; }

    [Column("start_date")]
    public DateTime StartDate { get; set; }

    [Column("end_date")]
    public DateTime? EndDate { get; set; }

    [Column("status")]
    [MaxLength(20)]
    public string Status { get; set; } = "Planned";

    public ICollection<LotState> LotStates { get; set; } = new List<LotState>();
}