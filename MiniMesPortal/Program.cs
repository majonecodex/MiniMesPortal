using Microsoft.EntityFrameworkCore;
using MiniMesPortal.Data;
using MiniMesPortal.Hubs;
using MiniMesPortal.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

builder.Services.AddDbContext<MesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<MesTelemetryBroadcaster>();
builder.Services.AddHostedService<LogFileIngestionService>();
builder.Services.AddHostedService<OeeCalculationBackgroundService>();
builder.Services.AddScoped<LotTraceabilityService>();
builder.Services.AddHostedService<MachineSimulatorBackgroundService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<MesTelemetryHub>("/hubs/telemetry");

app.Run();