# Mini-MES & Real-Time OEE Portal

A lightweight Manufacturing Execution System (MES) and real-time Overall Equipment Effectiveness (OEE) shop-floor monitor built with **ASP.NET Core MVC**, **Entity Framework Core**, **PostgreSQL**, **SignalR**, and **Chart.js**. Designed around semiconductor SMT/back-end manufacturing workflows (`SMT-01 → RFL-01 → AOI-01 → TST-01`).

## Key Features

- **Real-Time OEE & Telemetry Monitor:** Streams live station KPIs (OEE, Availability, Performance, Quality, Good/Scrap counts, and Downtime events) via SignalR (`MesTelemetryHub`) without page reloads.
- **Rolling OEE Trend Chart:** Visualizes rolling station OEE percentages across live telemetry ticks using Chart.js, paired with one-click station and error-only event filters.
- **Andon Downtime & Quality Alerts:** Automatically surfaces active `Error` events, downtime triggers, and scrap anomalies from the last 15 minutes in a high-contrast alert banner.
- **Automated Hot-Folder Log Ingestion:** Background worker (`LogFileIngestionService`) watches `C:\FactoryData\InboundLogs` for machine JSON logs, persists records to PostgreSQL, and archives processed files.
- **Strict Lot Genealogy & Station Routing:** Enforces linear station progression (`SMT-01 → RFL-01 → AOI-01 → TST-01`), rejects out-of-order scans, and logs failed QC holds/scrap with standardized defect codes (`D-001`, `D-002`, `D-003`).

## Tech Stack

- **Backend:** C# / .NET, ASP.NET Core MVC, Background `IHostedService` Workers
- **Real-Time Messaging:** ASP.NET Core SignalR
- **Database & ORM:** PostgreSQL (`mini_mes_db`), Entity Framework Core (Npgsql)
- **Frontend:** Razor Views, Bootstrap 5, Chart.js 4, Vanilla JS

## Local Setup & Configuration

1. **Prerequisites:**
   - .NET SDK (8.0 or later)
   - PostgreSQL running locally with database `mini_mes_db` created and seeded (`stations`, `work_orders`, `defect_codes`)

2. **Configure `appsettings.json`:**
   Update your PostgreSQL connection string and hot-folder settings:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=localhost;Port=5432;Database=mini_mes_db;Username=postgres;Password=YOUR_PASSWORD"
     },
     "HotFolder": {
       "InboundPath": "C:\\FactoryData\\InboundLogs",
       "ArchivePath": "C:\\FactoryData\\ProcessedLogs",
       "ErrorPath": "C:\\FactoryData\\ErrorLogs"
     },
     "MachineSimulator": {
       "Enabled": false
     }
   }
   ```
   *(Set `"MachineSimulator": { "Enabled": true }` when you want the background simulator to generate sample machine JSON logs automatically.)*

3. **Run the Application:**
   ```bash
   dotnet restore
   dotnet run
   ```
   Open the local HTTPS URL shown in the console (e.g., `https://localhost:7017`) to view the **Shop Floor OEE & Event Monitor**, or navigate to `/Traceability` for **Lot Genealogy & Station Routing**.

## Project Structure

- `Controllers/` — MVC controllers (`HomeController`, `TraceabilityController`)
- `Services/` — Core business logic and workers (`LogFileIngestionService`, `OeeCalculationBackgroundService`, `MachineSimulatorBackgroundService`, `LotTraceabilityService`, `MesTelemetryBroadcaster`)
- `Hubs/` — SignalR hub (`MesTelemetryHub`)
- `Models/` & `Data/` — EF Core entities and `MesDbContext`
- `Views/` & `wwwroot/js/` — Razor UI and live SignalR/Chart.js client (`telemetry-dashboard.js`)