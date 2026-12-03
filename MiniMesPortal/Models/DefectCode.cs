using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMesPortal.Models;

[Table("defect_codes")]
public class DefectCode
{
    [Key]
    [Column("defect_id")]
    public int DefectId { get; set; }

    [Column("defect_code")]
    [MaxLength(20)]
    public string DefectCodeValue { get; set; } = string.Empty;

    [Column("description")]
    [MaxLength(100)]
    public string Description { get; set; } = string.Empty;

    public ICollection<ProductionEvent> ProductionEvents { get; set; } = new List<ProductionEvent>();
}