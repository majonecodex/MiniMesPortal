// @ts-nocheck
(function () {
    const initialSnapshot = window["__initialSnapshot"] || {};
    window["__latestSnapshot"] = initialSnapshot;

    const MAX_TREND_POINTS = 20;
    const STATION_COLORS = {
        "SMT-01": "#0d6efd",
        "RFL-01": "#198754",
        "AOI-01": "#d97706",
        "TST-01": "#6f42c1"
    };

    const trendLabels = [];
    const trendSeries = {}; // stationCode -> number[]
    let oeeChart = null;

    let selectedStation = "ALL";
    let errorsOnly = false;

    function esc(str) {
        return String(str ?? "")
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;");
    }

    function updateTrendChart(stations) {
        const canvas = document.getElementById("oee-trend-chart");
        if (!canvas || typeof Chart === "undefined" || !Array.isArray(stations) || stations.length === 0) {
            return;
        }

        const timeLabel = new Date().toLocaleTimeString([], {
            hour: "2-digit",
            minute: "2-digit",
            second: "2-digit"
        });

        trendLabels.push(timeLabel);
        if (trendLabels.length > MAX_TREND_POINTS) {
            trendLabels.shift();
        }

        const seenCodes = new Set();
        stations.forEach(s => {
            const code = s.StationCode ?? s.stationCode;
            if (!code) return;
            seenCodes.add(code);
            if (!trendSeries[code]) {
                trendSeries[code] = new Array(Math.max(0, trendLabels.length - 1)).fill(null);
            }
            const oeePct = Number(((s.OeeScore ?? s.oeeScore ?? 0) * 100).toFixed(1));
            trendSeries[code].push(oeePct);
            if (trendSeries[code].length > MAX_TREND_POINTS) {
                trendSeries[code].shift();
            }
        });

        Object.keys(trendSeries).forEach(code => {
            if (!seenCodes.has(code)) {
                trendSeries[code].push(null);
                if (trendSeries[code].length > MAX_TREND_POINTS) {
                    trendSeries[code].shift();
                }
            }
        });

        const datasets = Object.keys(trendSeries).map((code, idx) => {
            const fallbackPalette = ["#0d6efd", "#198754", "#dc3545", "#0dcaf0", "#6610f2"];
            const color = STATION_COLORS[code] || fallbackPalette[idx % fallbackPalette.length];
            return {
                label: code,
                data: trendSeries[code],
                borderColor: color,
                backgroundColor: color,
                borderWidth: 2,
                pointRadius: 2,
                tension: 0.25,
                spanGaps: true
            };
        });

        if (!oeeChart) {
            oeeChart = new Chart(canvas.getContext("2d"), {
                type: "line",
                data: {
                    labels: trendLabels,
                    datasets: datasets
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    animation: false,
                    interaction: {
                        mode: "nearest",
                        intersect: false
                    },
                    plugins: {
                        legend: {
                            position: "top",
                            labels: {
                                boxWidth: 12,
                                font: { size: 11 }
                            }
                        }
                    },
                    scales: {
                        y: {
                            min: 0,
                            max: 100,
                            ticks: {
                                callback: v => v + "%",
                                font: { size: 11 }
                            }
                        },
                        x: {
                            ticks: {
                                maxTicksLimit: 8,
                                font: { size: 11 }
                            }
                        }
                    }
                }
            });
        } else {
            oeeChart.data.labels = trendLabels;
            oeeChart.data.datasets = datasets;
            oeeChart.update("none");
        }
    }

    function renderEventsTable(events) {
        const tbody = document.getElementById("events-tbody");
        if (!tbody) return;

        const filtered = (events || []).filter(ev => {
            const stationLabel = String(ev.StationLabel ?? ev.stationLabel ?? "");
            const eventType = String(ev.EventType ?? ev.eventType ?? "");

            const matchesStation = selectedStation === "ALL" || stationLabel.includes(selectedStation);
            const matchesError = !errorsOnly || eventType === "Error";
            return matchesStation && matchesError;
        });

        if (filtered.length === 0) {
            const msg = (selectedStation !== "ALL" || errorsOnly)
                ? "No matching production events for the active filter."
                : "No production events recorded yet.";
            tbody.innerHTML = `<tr><td colspan="9" class="text-center text-muted py-4">${esc(msg)}</td></tr>`;
            return;
        }

        tbody.innerHTML = filtered.map(ev => {
            const id = ev.EventId ?? ev.eventId;
            const rawTime = ev.EventTimeUtc ?? ev.eventTimeUtc;
            const localTime = rawTime ? new Date(rawTime).toLocaleString() : "-";
            const stationLabel = ev.StationLabel ?? ev.stationLabel;
            const lotSerial = ev.LotSerial ?? ev.lotSerial;
            const eventType = ev.EventType ?? ev.eventType;
            const good = ev.GoodCount ?? ev.goodCount ?? 0;
            const scrap = ev.ScrapCount ?? ev.scrapCount ?? 0;
            const defect = ev.DefectLabel ?? ev.defectLabel;
            const dtCode = ev.DowntimeReasonCode ?? ev.downtimeReasonCode;
            const typeBadge = eventType === "Error" ? "bg-danger text-white" : "bg-light text-dark border";

            return `
                <tr style="font-variant-numeric: tabular-nums;">
                    <td>${id}</td>
                    <td>${esc(localTime)}</td>
                    <td>${esc(stationLabel)}</td>
                    <td>${esc(lotSerial)}</td>
                    <td><span class="badge ${typeBadge}">${esc(eventType)}</span></td>
                    <td class="text-end text-success fw-semibold">${good}</td>
                    <td class="text-end text-danger fw-semibold">${scrap}</td>
                    <td>${esc(defect)}</td>
                    <td>${esc(dtCode)}</td>
                </tr>`;
        }).join("");
    }

    function renderSnapshot(data, recordTrend = true) {
        if (!data) return;

        const banner = document.getElementById("andon-banner");
        const list = document.getElementById("andon-list");
        const countBadge = document.getElementById("andon-count");
        const alerts = data.ActiveAndonAlerts || data.activeAndonAlerts || [];

        if (banner && list && countBadge) {
            if (alerts.length > 0) {
                banner.classList.remove("d-none");
                countBadge.textContent = `${alerts.length} Active`;
                list.innerHTML = alerts.map(a => {
                    const code = a.StationCode ?? a.stationCode;
                    const name = a.StationName ?? a.stationName;
                    const type = a.EventType ?? a.eventType;
                    const reason = a.Reason ?? a.reason;
                    const scrap = a.ScrapCount ?? a.scrapCount ?? 0;
                    const timeVal = a.EventTimeUtc ?? a.eventTimeUtc;
                    const formattedTime = timeVal ? new Date(timeVal).toLocaleTimeString() : "-";
                    return `<li><strong>${esc(code)}</strong> (${esc(name)}) &mdash; <span class="badge bg-dark">${esc(type)}</span> ${esc(reason)} (Scrap: ${scrap}) at ${esc(formattedTime)}</li>`;
                }).join("");
            } else {
                banner.classList.add("d-none");
                list.innerHTML = "";
            }
        }

        const cardsRow = document.getElementById("station-cards-row");
        const stations = data.Stations || data.stations || [];
        if (cardsRow) {
            cardsRow.innerHTML = stations.map(s => {
                const code = s.StationCode ?? s.stationCode;
                const name = s.StationName ?? s.stationName;
                const id = s.StationId ?? s.stationId;
                const oeePct = ((s.OeeScore ?? s.oeeScore ?? 0) * 100).toFixed(1);
                const availPct = ((s.Availability ?? s.availability ?? 0) * 100).toFixed(1);
                const perfPct = ((s.Performance ?? s.performance ?? 0) * 100).toFixed(1);
                const qualPct = ((s.Quality ?? s.quality ?? 0) * 100).toFixed(1);
                const good = s.GoodUnits ?? s.goodUnits ?? 0;
                const scrap = s.ScrapUnits ?? s.scrapUnits ?? 0;
                const downtime = s.DowntimeEvents ?? s.downtimeEvents ?? 0;
                const calcRaw = s.LastCalculatedAt ?? s.lastCalculatedAt;
                const updatedText = calcRaw ? new Date(calcRaw).toLocaleTimeString() : "No data yet";

                const numericOee = parseFloat(oeePct);
                const badgeClass = numericOee >= 85 ? "bg-success" : numericOee >= 60 ? "bg-warning text-dark" : "bg-danger";

                return `
                    <div class="col-12 col-sm-6 col-xl-3">
                        <div class="card h-100 shadow-sm border">
                            <div class="card-body">
                                <div class="d-flex justify-content-between align-items-start mb-2">
                                    <div>
                                        <span class="badge ${badgeClass} me-1">${esc(code)}</span>
                                        <span class="fw-semibold">${esc(name)}</span>
                                    </div>
                                    <span class="text-muted small">#${id}</span>
                                </div>
                                <div class="display-6 fw-bold mb-2" style="font-variant-numeric: tabular-nums;">${oeePct}%</div>
                                <div class="small text-muted mb-3" style="font-variant-numeric: tabular-nums;">
                                    A: <strong>${availPct}%</strong> &bull;
                                    P: <strong>${perfPct}%</strong> &bull;
                                    Q: <strong>${qualPct}%</strong>
                                </div>
                                <div class="d-flex justify-content-between small border-top pt-2" style="font-variant-numeric: tabular-nums;">
                                    <span>Good: <strong class="text-success">${good}</strong></span>
                                    <span>Scrap: <strong class="text-danger">${scrap}</strong></span>
                                    <span>Downtime: <strong>${downtime}</strong></span>
                                </div>
                                <div class="text-muted small mt-2" style="font-size: 0.75rem; font-variant-numeric: tabular-nums;">
                                    Updated: ${esc(updatedText)}
                                </div>
                            </div>
                        </div>
                    </div>`;
            }).join("");
        }

        if (recordTrend) {
            updateTrendChart(stations);
        }

        const events = data.RecentEvents || data.recentEvents || [];
        renderEventsTable(events);

        const syncEl = document.getElementById("last-sync-time");
        if (syncEl) {
            syncEl.textContent = "Last pushed: " + new Date().toLocaleTimeString();
        }
    }

    // Wire up station & error filter controls
    const filterGroup = document.getElementById("station-filter-group");
    if (filterGroup) {
        filterGroup.querySelectorAll("button[data-station]").forEach(btn => {
            btn.addEventListener("click", () => {
                selectedStation = btn.getAttribute("data-station") || "ALL";
                filterGroup.querySelectorAll("button[data-station]").forEach(b => {
                    const active = b === btn;
                    b.classList.toggle("btn-dark", active);
                    b.classList.toggle("active", active);
                    b.classList.toggle("btn-outline-secondary", !active);
                });
                const latest = window["__latestSnapshot"] || initialSnapshot;
                renderEventsTable(latest.RecentEvents || latest.recentEvents || []);
            });
        });
    }

    const errorsOnlyBtn = document.getElementById("errors-only-btn");
    if (errorsOnlyBtn) {
        errorsOnlyBtn.addEventListener("click", () => {
            errorsOnly = !errorsOnly;
            errorsOnlyBtn.setAttribute("aria-pressed", String(errorsOnly));
            errorsOnlyBtn.classList.toggle("btn-danger", errorsOnly);
            errorsOnlyBtn.classList.toggle("btn-outline-danger", !errorsOnly);
            const latest = window["__latestSnapshot"] || initialSnapshot;
            renderEventsTable(latest.RecentEvents || latest.recentEvents || []);
        });
    }

    renderSnapshot(initialSnapshot, true);

    const statusBadge = document.getElementById("live-status");
    const refreshBtn = document.getElementById("manual-refresh-btn");

    if (refreshBtn) {
        refreshBtn.addEventListener("click", () => {
            renderSnapshot(window["__latestSnapshot"] || initialSnapshot, false);
        });
    }

    if (typeof signalR === "undefined") {
        if (statusBadge) {
            statusBadge.className = "badge bg-warning text-dark";
            statusBadge.textContent = "SignalR Client Unavailable";
        }
        return;
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/telemetry")
        .withAutomaticReconnect()
        .build();

    connection.on("TelemetryUpdated", (snapshot) => {
        window["__latestSnapshot"] = snapshot;
        renderSnapshot(snapshot, true);
    });

    async function startHub() {
        try {
            await connection.start();
            if (statusBadge) {
                statusBadge.className = "badge bg-success";
                statusBadge.textContent = "Live (SignalR Connected)";
            }
        } catch (err) {
            if (statusBadge) {
                statusBadge.className = "badge bg-warning text-dark";
                statusBadge.textContent = "Reconnecting...";
            }
            setTimeout(startHub, 4000);
        }
    }

    connection.onreconnecting(() => {
        if (statusBadge) {
            statusBadge.className = "badge bg-warning text-dark";
            statusBadge.textContent = "Reconnecting...";
        }
    });

    connection.onreconnected(() => {
        if (statusBadge) {
            statusBadge.className = "badge bg-success";
            statusBadge.textContent = "Live (SignalR Connected)";
        }
    });

    startHub();
})();