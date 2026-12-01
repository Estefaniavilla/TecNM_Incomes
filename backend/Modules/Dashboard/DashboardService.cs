using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.Dashboard;

/// <summary>
/// Domain service encapsulating role-scoped dashboard KPIs, payment breakdowns,
/// weekly revenue trends, top concepts, recent receipts, and PDF export generation.
/// </summary>
public sealed class DashboardService(
    TecNMDbContext dbContext,
    ILogger<DashboardService> logger)
{
    /// <summary>
    /// Computes complete dashboard indicators scoped by the authenticated user's role and shift.
    /// Admin/Auditor see global institutional figures; Cashiers see only their assigned shift/user transactions.
    /// </summary>
    public async Task<DashboardIndicadoresDTO> GetIndicadoresAsync(
        string periodo,
        string username,
        string userDisplayName,
        string role,
        CancellationToken cancellationToken = default)
    {
        var normalizedPeriodo = (periodo ?? "hoy").Trim().ToLowerInvariant();
        if (normalizedPeriodo is not ("hoy" or "semana" or "mes"))
        {
            normalizedPeriodo = "hoy";
        }

        var normalizedRole = string.IsNullOrWhiteSpace(role) ? "Admin" : role.Trim();
        var normalizedUsername = string.IsNullOrWhiteSpace(username) ? "admin" : username.Trim();
        var displayName = string.IsNullOrWhiteSpace(userDisplayName) ? "Administrador General" : userDisplayName.Trim();

        try
        {
            // 1. Base query scoped by role and shift
            var (receiptsQuery, scopeLabel) = BuildRoleScopedQuery(normalizedUsername, displayName, normalizedRole);

            var allScopedReceipts = await receiptsQuery
                .Include(r => r.Detalles)
                .OrderByDescending(r => r.FechaOperacion)
                .ToListAsync(cancellationToken);

            // 2. Reference date (today if receipts exist today, otherwise most recent receipt date)
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var hasToday = allScopedReceipts.Any(r => DateOnly.FromDateTime(r.FechaOperacion.UtcDateTime) == today);
            var refDate = hasToday || allScopedReceipts.Count == 0
                ? today
                : DateOnly.FromDateTime(allScopedReceipts[0].FechaOperacion.UtcDateTime);

            // 3. Filter receipts by active period ('hoy' | 'semana' | 'mes')
            var periodReceipts = FilterByPeriod(allScopedReceipts, refDate, normalizedPeriodo);
            var activeReceipts = periodReceipts.Where(r => !string.Equals(r.Estado, "CANCELADO", StringComparison.OrdinalIgnoreCase)).ToList();

            // 4. Top KPI Calculations
            var totalRevenue = activeReceipts.Sum(r => r.Total);
            var targetGoal = normalizedPeriodo switch
            {
                "hoy" => string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase) ? 165000m : 65000m,
                "semana" => string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase) ? 850000m : 320000m,
                _ => string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase) ? 3200000m : 1250000m
            };

            var totalIssuedReceipts = activeReceipts.Count;
            var lastFolio = periodReceipts.Count > 0
                ? periodReceipts.Max(r => r.NumeroRecibo).ToString()
                : "0";
            var averagePerReceipt = totalIssuedReceipts > 0
                ? Math.Round(totalRevenue / totalIssuedReceipts, 2)
                : 0m;

            // 5. Student attendance & pending debt compliance
            var attendedEnrollments = activeReceipts
                .Select(r => r.AlumnoMatricula)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var totalStudentsAttended = attendedEnrollments.Count;

            var enrollmentsWithDebt = await dbContext.Adeudos
                .AsNoTracking()
                .Where(a => a.Estado == "PENDIENTE" || a.Estado == "PARCIAL")
                .Select(a => a.Matricula)
                .Distinct()
                .ToListAsync(cancellationToken);

            var debtSet = new HashSet<string>(enrollmentsWithDebt, StringComparer.OrdinalIgnoreCase);
            var withDebtCount = attendedEnrollments.Count(m => debtSet.Contains(m));
            var pctUpToDate = totalStudentsAttended > 0
                ? (int)Math.Round(((totalStudentsAttended - withDebtCount) / (double)totalStudentsAttended) * 100)
                : 100;
            var pctWithDebt = 100 - pctUpToDate;

            // 6. Recovered Debts
            var activeDetails = activeReceipts.SelectMany(r => r.Detalles.Select(d => new { r.AlumnoMatricula, Detail = d })).ToList();
            var regularizationDetails = activeDetails.Where(x =>
            {
                var desc = x.Detail.Descripcion.ToLowerInvariant();
                return desc.Contains("adeudo") || desc.Contains("previo") || desc.Contains("regularizacion") || desc.Contains("especial");
            }).ToList();

            var recoveredDebtsAmount = regularizationDetails.Sum(x => x.Detail.ImporteTotal);
            var studentsDebtRecovered = regularizationDetails
                .Select(x => x.AlumnoMatricula)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            // 7. Payment Methods Breakdown
            var paymentMethods = BuildPaymentMethodsBreakdown(activeReceipts);

            // 8. Weekly Revenue Trend (Monday - Saturday)
            var (weeklyTrend, weeklyAverage) = BuildWeeklyTrend(allScopedReceipts, refDate);

            // 9. Top 4 Revenue Concepts
            var topConcepts = BuildTopConcepts(activeDetails.Select(x => x.Detail).ToList());

            // 10. Recent Receipts with Real Student Matriculas & Names (verified against Alumnos table if needed)
            var sourceForTable = periodReceipts.Count > 0 ? periodReceipts : allScopedReceipts;
            var recentSlice = sourceForTable.Take(5).ToList();
            var enrollmentLookup = recentSlice.Select(r => r.AlumnoMatricula).Distinct().ToList();
            var studentsMap = await dbContext.Alumnos
                .AsNoTracking()
                .Where(a => enrollmentLookup.Contains(a.Matricula))
                .ToDictionaryAsync(a => a.Matricula, a => a.NombreCompleto, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var recentReceipts = recentSlice.Select(r =>
            {
                var realName = !string.IsNullOrWhiteSpace(r.AlumnoNombre) && !r.AlumnoNombre.Equals("Estudiante TecNM", StringComparison.OrdinalIgnoreCase)
                    ? r.AlumnoNombre
                    : (studentsMap.TryGetValue(r.AlumnoMatricula, out var dbName) ? dbName : r.AlumnoNombre);

                return new ReciboDashboardItemDTO(
                    Id: r.Id,
                    Folio: r.NumeroRecibo > 0 ? r.NumeroRecibo.ToString() : r.FolioAdministrativo,
                    Matricula: r.AlumnoMatricula,
                    Alumno: realName,
                    MetodoPago: FormatPaymentMethod(r.MetodoPago, r.ReferenciaBancaria),
                    Monto: r.Total,
                    Estado: string.Equals(r.Estado, "CANCELADO", StringComparison.OrdinalIgnoreCase) ? "Cancelado" : "Pagado",
                    FechaOperacion: r.FechaOperacion,
                    CajeroUsuario: r.CajeroUsuario);
            }).ToList();

            return new DashboardIndicadoresDTO(
                UsuarioActual: displayName,
                RolActual: normalizedRole,
                ScopeLabel: scopeLabel,
                Periodo: normalizedPeriodo,
                FechaReferencia: refDate.ToString("yyyy-MM-dd"),
                RecaudacionTotal: totalRevenue,
                MetaObjetivo: targetGoal,
                TotalRecibosEmitidos: totalIssuedReceipts,
                UltimoFolio: lastFolio,
                PromedioPorRecibo: averagePerReceipt,
                TotalAlumnosAtendidos: totalStudentsAttended,
                PorcentajeAlCorriente: pctUpToDate,
                PorcentajeConAdeudo: pctWithDebt,
                AdeudosRecuperadosMonto: recoveredDebtsAmount,
                AlumnosAdeudoRecuperado: studentsDebtRecovered,
                MetodosPago: paymentMethods,
                TendenciaSemanal: weeklyTrend,
                PromedioSemanal: weeklyAverage,
                ConceptosTop: topConcepts,
                UltimosRecibos: recentReceipts);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error computing dashboard indicators for user '{User}' with role '{Role}'", normalizedUsername, normalizedRole);
            throw;
        }
    }

    /// <summary>
    /// Generates an official PDF byte stream for the current role-scoped dashboard cut.
    /// </summary>
    public async Task<byte[]> ExportarCortePdfAsync(
        string periodo,
        string username,
        string userDisplayName,
        string role,
        CancellationToken cancellationToken = default)
    {
        var indicators = await GetIndicadoresAsync(periodo, username, userDisplayName, role, cancellationToken);
        return DashboardPdfBuilder.BuildCortePdf(indicators);
    }

    private (IQueryable<Recibo> Query, string ScopeLabel) BuildRoleScopedQuery(
        string username,
        string displayName,
        string role)
    {
        var baseQuery = dbContext.Recibos.AsNoTracking();

        if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "Auditor", StringComparison.OrdinalIgnoreCase))
        {
            return (baseQuery, "Vista Global (Administrador)");
        }

        if (string.Equals(role, "Cajero", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(username, "cajero1", StringComparison.OrdinalIgnoreCase)
                || displayName.Contains("Matutino", StringComparison.OrdinalIgnoreCase))
            {
                return (
                    baseQuery.Where(r => r.CajeroUsuario == "cajero1"
                        || r.CajeroUsuario == "Cajero Turno Matutino"
                        || r.CajeroNombre.Contains("Matutino")),
                    "Turno Matutino (cajero1)");
            }

            if (string.Equals(username, "cajero2", StringComparison.OrdinalIgnoreCase)
                || displayName.Contains("Vespertino", StringComparison.OrdinalIgnoreCase)
                || displayName.Contains("Nocturno", StringComparison.OrdinalIgnoreCase))
            {
                return (
                    baseQuery.Where(r => r.CajeroUsuario == "cajero2"
                        || r.CajeroUsuario == "Cajero Turno Nocturno"
                        || r.CajeroUsuario == "Cajero Turno Vespertino"
                        || r.CajeroNombre.Contains("Nocturno")
                        || r.CajeroNombre.Contains("Vespertino")),
                    "Turno Vespertino / Nocturno (cajero2)");
            }
        }

        return (
            baseQuery.Where(r => r.CajeroUsuario == username || r.CajeroNombre == displayName),
            $"Usuario ({username})");
    }

    private static List<Recibo> FilterByPeriod(List<Recibo> recibos, DateOnly refDate, string periodo)
    {
        if (periodo == "hoy")
        {
            return recibos.Where(r => DateOnly.FromDateTime(r.FechaOperacion.UtcDateTime) == refDate).ToList();
        }

        if (periodo == "semana")
        {
            var dayOfWeek = (int)refDate.DayOfWeek; // 0 = Sun, 1 = Mon
            var distToMon = (dayOfWeek + 6) % 7;
            var monday = refDate.AddDays(-distToMon);
            var sunday = monday.AddDays(6);

            return recibos.Where(r =>
            {
                var d = DateOnly.FromDateTime(r.FechaOperacion.UtcDateTime);
                return d >= monday && d <= sunday;
            }).ToList();
        }

        if (periodo == "mes")
        {
            return recibos.Where(r =>
            {
                var d = DateOnly.FromDateTime(r.FechaOperacion.UtcDateTime);
                return d.Year == refDate.Year && d.Month == refDate.Month;
            }).ToList();
        }

        return recibos;
    }

    private static List<MetodoPagoDesgloseDTO> BuildPaymentMethodsBreakdown(List<Recibo> activeReceipts)
    {
        decimal card = 0m, transfer = 0m, cash = 0m, referenced = 0m;

        foreach (var r in activeReceipts)
        {
            var method = (r.MetodoPago ?? string.Empty).ToUpperInvariant();
            if (method.Contains("TARJETA") || method.Contains("CREDITO") || method.Contains("DEBITO"))
            {
                card += r.Total;
            }
            else if (method.Contains("SPEI") || method.Contains("TRANSFERENCIA"))
            {
                transfer += r.Total;
            }
            else if (method.Contains("DEPOSITO") || (!string.IsNullOrWhiteSpace(r.ReferenciaBancaria) && r.ReferenciaBancaria != "0"))
            {
                referenced += r.Total;
            }
            else
            {
                cash += r.Total;
            }
        }

        var total = card + transfer + cash + referenced;
        int Pct(decimal v) => total > 0 ? (int)Math.Round((v / total) * 100) : 0;

        return
        [
            new("tarjeta", "Tarjeta Débito/Crédito", card, Pct(card), "#1B396A"),
            new("transferencia", "Transferencia SPEI", transfer, Pct(transfer), "#3B82F6"),
            new("efectivo", "Efectivo", cash, Pct(cash), "#C5A059"),
            new("referenciado", "Depósito Referenciado", referenced, Pct(referenced), "#10B981")
        ];
    }

    private static (List<DiaBarraDTO> Bars, decimal Average) BuildWeeklyTrend(List<Recibo> allReceipts, DateOnly refDate)
    {
        var dayOfWeek = (int)refDate.DayOfWeek;
        var distToMon = (dayOfWeek + 6) % 7;
        var monday = refDate.AddDays(-distToMon);
        var sunday = monday.AddDays(6);

        var dayNames = new Dictionary<int, string>
        {
            [1] = "Lun", [2] = "Mar", [3] = "Mié", [4] = "Jue", [5] = "Vie", [6] = "Sáb"
        };

        var accumulated = new Dictionary<int, decimal>
        {
            [1] = 0m, [2] = 0m, [3] = 0m, [4] = 0m, [5] = 0m, [6] = 0m
        };

        foreach (var r in allReceipts)
        {
            if (string.Equals(r.Estado, "CANCELADO", StringComparison.OrdinalIgnoreCase)) continue;
            var d = DateOnly.FromDateTime(r.FechaOperacion.UtcDateTime);
            if (d < monday || d > sunday) continue;
            var dow = (int)d.DayOfWeek;
            if (dow >= 1 && dow <= 6)
            {
                accumulated[dow] += r.Total;
            }
        }

        var maxAmount = Math.Max(accumulated.Values.Max(), 1000m);
        var maxDay = accumulated.OrderByDescending(kv => kv.Value).First().Key;

        var bars = accumulated.Select(kv =>
        {
            var amount = kv.Value;
            var pct = amount > 0 ? (int)Math.Min(100, Math.Max(15, Math.Round((amount / maxAmount) * 100))) : 8;
            var label = amount >= 1000
                ? $"${(amount / 1000m):0.#}k"
                : $"${amount:0}";

            return new DiaBarraDTO(
                Dia: dayNames[kv.Key],
                DiaCorto: dayNames[kv.Key],
                Monto: amount,
                EtiquetaK: label,
                PorcentajeAltura: pct,
                EsDestacado: amount > 0 && kv.Key == maxDay);
        }).ToList();

        var average = Math.Round(accumulated.Values.Average(), 2);
        return (bars, average);
    }

    private static List<ConceptoProgresoDTO> BuildTopConcepts(List<DetalleRecibo> details)
    {
        if (details.Count == 0) return [];

        var grouped = details
            .GroupBy(d => string.IsNullOrWhiteSpace(d.Descripcion) ? "Otros Derechos" : d.Descripcion.Trim())
            .Select(g => new { Name = g.Key, Amount = g.Sum(x => x.ImporteTotal) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        var total = grouped.Sum(x => x.Amount);

        return grouped
            .Take(4)
            .Select(x => new ConceptoProgresoDTO(
                Nombre: x.Name,
                Monto: x.Amount,
                Porcentaje: total > 0 ? (int)Math.Round((x.Amount / total) * 100) : 0))
            .ToList();
    }

    private static string FormatPaymentMethod(string? paymentMethod, string? reference)
    {
        var method = (paymentMethod ?? string.Empty).ToUpperInvariant();
        if (method.Contains("TARJETA") || method.Contains("CREDITO") || method.Contains("DEBITO")) return "Tarjeta Débito";
        if (method.Contains("SPEI") || method.Contains("TRANSFERENCIA")) return "Transferencia SPEI";
        if (method.Contains("DEPOSITO") || (!string.IsNullOrWhiteSpace(reference) && reference != "0")) return "Depósito Bancario";
        return "Efectivo";
    }
}

