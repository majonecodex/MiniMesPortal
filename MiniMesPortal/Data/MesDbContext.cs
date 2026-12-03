using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Models;

namespace MiniMesPortal.Data;

public class MesDbContext : DbContext
{
    public MesDbContext(DbContextOptions<MesDbContext> options) : base(options)
    {
    }

    public DbSet<Station> Stations => Set<Station>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<LotState> LotStates => Set<LotState>();
    public DbSet<DefectCode> DefectCodes => Set<DefectCode>();
    public DbSet<ProductionEvent> ProductionEvents => Set<ProductionEvent>();

    public DbSet<OeeRecord> OeeRecords => Set<OeeRecord>();
}