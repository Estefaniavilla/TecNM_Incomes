using Microsoft.EntityFrameworkCore;
using TecNM.Api.Data;
using TecNM.Api.Modules.Reportes.Exporters;

namespace TecNM.Api.Modules.Reportes;

/// <summary>
/// Domain service orchestrating the generation and multi-format export (PDF, CSV, Word)
/// of financial policies, debtor rosters, income statements, and official cash receipts.
/// </summary>
public sealed class ReportesService(
    TecNMDbContext dbContext)
{
    /// <summary>
    /// Exports Revenue Policy (Póliza de Ingresos) in either Accounting Account summary or Movement Detail mode.
    /// </summary>
    public async Task<ExportResultDTO> ExportarPolizaAsync(
        ReportePolizaFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        var startDate = ParseDate(filter.FechaInicio) ?? DateTimeOffset.UtcNow.AddDays(-30);
        var endDate = ParseDate(filter.FechaFin, isEndOfDay: true) ?? DateTimeOffset.UtcNow;

        var query = dbContext.DetallesRecibo
            .AsNoTracking()
            .Include(d => d.Recibo)
            .Include(d => d.Concepto)
            .Where(d => d.Recibo != null &&
                        d.Recibo.FechaOperacion >= startDate &&
                        d.Recibo.FechaOperacion <= endDate &&
                        d.Recibo.Estado != "CANCELADO");

        if (!string.IsNullOrWhiteSpace(filter.FormaPago))
        {
            var paymentFilter = filter.FormaPago.Trim().ToUpperInvariant();
            query = query.Where(d => d.Recibo!.MetodoPago.ToUpper().Contains(paymentFilter));
        }

        if (!string.IsNullOrWhiteSpace(filter.CuentaContable))
        {
            var accountFilter = filter.CuentaContable.Trim();
            query = query.Where(d => d.Concepto != null && d.Concepto.Clave.Contains(accountFilter));
        }

        var lineItems = await query.ToListAsync(cancellationToken);

        var cashTotal = lineItems
            .Where(d => d.Recibo != null && d.Recibo.MetodoPago.ToUpper().Contains("EFECTIVO"))
            .Sum(d => d.ImporteTotal);

        var bankTotal = lineItems
            .Where(d => d.Recibo != null && !d.Recibo.MetodoPago.ToUpper().Contains("EFECTIVO"))
            .Sum(d => d.ImporteTotal);

        var grandTotal = lineItems.Sum(d => d.ImporteTotal);

        ReportDocumentData docData;
        var periodLabel = $"Del {startDate:yyyy-MM-dd} al {endDate:yyyy-MM-dd}";

        if (filter.Modo?.ToLowerInvariant() == "detalle")
        {
            // MOVEMENT DETAIL MODE
            var headers = new List<string> { "FOLIO", "FECHA", "MATRICULA", "ALUMNO", "CONCEPTO", "METODO", "IMPORTE" };
            var rows = lineItems
                .OrderBy(d => d.Recibo?.NumeroRecibo)
                .Select(d => new List<string>
                {
                    d.Recibo?.NumeroRecibo.ToString() ?? "-",
                    d.Recibo?.FechaOperacion.ToString("yyyy-MM-dd") ?? "-",
                    d.Recibo?.AlumnoMatricula ?? "-",
                    Truncate(d.Recibo?.AlumnoNombre ?? "-", 25),
                    Truncate(d.Descripcion, 28),
                    d.Recibo?.MetodoPago ?? "-",
                    $"${d.ImporteTotal:N2}"
                })
                .ToList();

            docData = new ReportDocumentData(
                Title: "Poliza de Ingresos Propios - Detalle de Movimientos",
                Subtitle: periodLabel,
                Metadata: new List<string>
                {
                    $"Filtro Forma de Pago: {filter.FormaPago ?? "TODAS"}",
                    $"Filtro Cuenta Contable: {filter.CuentaContable ?? "TODAS"}",
                    $"Total Movimientos: {rows.Count}"
                },
                Headers: headers,
                Rows: rows,
                Totals: new List<(string Label, string Value)>
                {
                    ("TOTAL COBRO EN CAJA (EFECTIVO)", $"${cashTotal:N2} MXN"),
                    ("TOTAL DEPOSITO BANCARIO", $"${bankTotal:N2} MXN"),
                    ("TOTAL POLIZA DE INGRESOS", $"${grandTotal:N2} MXN")
                }
            );
        }
        else
        {
            // ACCOUNTING ACCOUNT SUMMARY MODE
            var grouped = lineItems
                .GroupBy(d => new
                {
                    AccountCode = d.Concepto != null && !string.IsNullOrWhiteSpace(d.Concepto.Clave) ? d.Concepto.Clave : "5200-001-002",
                    Description = d.Descripcion
                })
                .Select(g => new
                {
                    g.Key.AccountCode,
                    g.Key.Description,
                    MovementCount = g.Count(),
                    Total = g.Sum(x => x.ImporteTotal)
                })
                .OrderBy(g => g.AccountCode)
                .ThenBy(g => g.Description)
                .ToList();

            var headers = new List<string> { "CUENTA CONTABLE", "CONCEPTO DE INGRESO", "MOVIMIENTOS", "IMPORTE TOTAL" };
            var rows = grouped.Select(g => new List<string>
            {
                g.AccountCode,
                Truncate(g.Description, 45),
                g.MovementCount.ToString(),
                $"${g.Total:N2}"
            }).ToList();

            docData = new ReportDocumentData(
                Title: "Poliza Unica de Ingresos Propios - Resumen Contable",
                Subtitle: periodLabel,
                Metadata: new List<string>
                {
                    $"Criterio de Periodo: {periodLabel}",
                    $"Cuentas Registradas: {rows.Count}",
                    $"Forma de Pago: {filter.FormaPago ?? "TODAS"}"
                },
                Headers: headers,
                Rows: rows,
                Totals: new List<(string Label, string Value)>
                {
                    ("TOTAL COBRO EN CAJA (EFECTIVO)", $"${cashTotal:N2} MXN"),
                    ("TOTAL DEPOSITO BANCARIO", $"${bankTotal:N2} MXN"),
                    ("TOTAL POLIZA DE INGRESOS", $"${grandTotal:N2} MXN")
                }
            );
        }

        return GenerateFileResult(docData, filter.Formato, "Poliza_Ingresos");
    }

    /// <summary>
    /// Exports Debtors Roster (Reporte de Deudores) filtered by academic term and status.
    /// </summary>
    public async Task<ExportResultDTO> ExportarDeudoresAsync(
        ReporteDeudoresFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Include(a => a.Alumno)
            .Include(a => a.Periodo)
            .Where(a => a.SaldoPendiente > 0 && a.Estado != "PAGADO" && a.Estado != "CANCELADO");

        if (!string.IsNullOrWhiteSpace(filter.Periodo))
        {
            query = query.Where(a => a.Periodo != null && a.Periodo.Codigo.Contains(filter.Periodo));
        }

        if (filter.CarreraId.HasValue && filter.CarreraId.Value > 0)
        {
            query = query.Where(a => a.Alumno != null && a.Alumno.IdCarrera == filter.CarreraId.Value);
        }

        if (filter.SoloInscritos)
        {
            query = query.Where(a => a.Alumno != null && a.Alumno.Estatus == "Inscrito");
        }

        if (!string.IsNullOrWhiteSpace(filter.FechaCorte) && DateOnly.TryParse(filter.FechaCorte, out var cutoffDate))
        {
            query = query.Where(a => a.FechaLimite == null || a.FechaLimite <= cutoffDate);
        }

        var debts = await query
            .OrderBy(a => a.Matricula)
            .Take(1000)
            .ToListAsync(cancellationToken);

        var headers = new List<string> { "MATRICULA", "ALUMNO", "CARRERA", "SEM", "CONCEPTO ADEUDO", "SALDO PENDIENTE", "ESTADO" };
        var rows = debts.Select(a => new List<string>
        {
            a.Matricula,
            Truncate(a.Alumno?.NombreCompleto ?? "ALUMNO SIN ASIGNAR", 26),
            Truncate(a.Alumno?.Carrera ?? "N/D", 16),
            a.Alumno?.Semestre.ToString() ?? "1",
            Truncate(a.ConceptoCobro, 24),
            $"${a.SaldoPendiente:N2}",
            a.Estado
        }).ToList();

        var totalDebt = debts.Sum(a => a.SaldoPendiente);

        var docData = new ReportDocumentData(
            Title: "Reporte Institucional de Deudores y Cartera Vencida",
            Subtitle: $"Periodo: {filter.Periodo ?? "Vigente"}  |  Fecha de Corte: {filter.FechaCorte ?? DateTime.Now.ToString("yyyy-MM-dd")}",
            Metadata: new List<string>
            {
                $"Total Alumnos con Adeudo: {debts.Select(a => a.Matricula).Distinct().Count()}",
                $"Total Partidas Vencidas: {debts.Count}",
                $"Filtro Solo Inscritos: {(filter.SoloInscritos ? "SI" : "NO")}"
            },
            Headers: headers,
            Rows: rows,
            Totals: new List<(string Label, string Value)>
            {
                ("TOTAL CARTERA PENDIENTE DE COBRO", $"${totalDebt:N2} MXN")
            }
        );

        return GenerateFileResult(docData, filter.Formato, "Reporte_Deudores");
    }

    /// <summary>
    /// Exports Income Activity Report (Reporte de Ingresos).
    /// </summary>
    public async Task<ExportResultDTO> ExportarIngresosAsync(
        ReporteIngresosFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        var startDate = ParseDate(filter.FechaInicio) ?? DateTimeOffset.UtcNow.AddDays(-7);
        var endDate = ParseDate(filter.FechaFin, isEndOfDay: true) ?? DateTimeOffset.UtcNow;

        var query = dbContext.Recibos
            .AsNoTracking()
            .Include(r => r.Detalles)
            .Where(r => r.FechaOperacion >= startDate &&
                        r.FechaOperacion <= endDate &&
                        r.Estado != "CANCELADO");

        if (!string.IsNullOrWhiteSpace(filter.Cajero))
        {
            query = query.Where(r => r.CajeroUsuario.Contains(filter.Cajero));
        }

        var receipts = await query
            .OrderBy(r => r.NumeroRecibo)
            .Take(1000)
            .ToListAsync(cancellationToken);

        var headers = new List<string> { "FOLIO", "FECHA", "MATRICULA", "ALUMNO", "METODO", "CAJERO", "TOTAL" };
        var rows = receipts.Select(r => new List<string>
        {
            r.NumeroRecibo.ToString(),
            r.FechaOperacion.ToString("yyyy-MM-dd HH:mm"),
            r.AlumnoMatricula,
            Truncate(r.AlumnoNombre, 28),
            r.MetodoPago,
            r.CajeroUsuario,
            $"${r.Total:N2}"
        }).ToList();

        var totalCollected = receipts.Sum(r => r.Total);

        var docData = new ReportDocumentData(
            Title: "Reporte Concentrado de Ingresos en Caja",
            Subtitle: $"Del {startDate:yyyy-MM-dd} al {endDate:yyyy-MM-dd}",
            Metadata: new List<string>
            {
                $"Total de Recibos Emitidos: {receipts.Count}",
                $"Cajero: {filter.Cajero ?? "TODOS"}"
            },
            Headers: headers,
            Rows: rows,
            Totals: new List<(string Label, string Value)>
            {
                ("TOTAL GENERAL DE INGRESOS", $"${totalCollected:N2} MXN")
            }
        );

        return GenerateFileResult(docData, filter.Formato, "Reporte_Ingresos");
    }

    /// <summary>
    /// Exports Official Cash Receipt (Recibo Oficial) in PDF, CSV, or Word format.
    /// </summary>
    public async Task<ExportResultDTO> ExportarReciboAsync(
        long receiptNumber,
        string format = ReportExportFormat.Pdf,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Recibos
            .AsNoTracking()
            .Include(r => r.Detalles)
            .FirstOrDefaultAsync(r => r.NumeroRecibo == receiptNumber, cancellationToken);

        if (receipt == null)
        {
            throw new KeyNotFoundException($"El recibo #{receiptNumber} no fue encontrado.");
        }

        var headers = new List<string> { "CANT.", "DESCRIPCION DEL CONCEPTO", "CUOTA UNITARIA", "DESCUENTO", "IMPORTE" };
        var rows = receipt.Detalles.Select(d => new List<string>
        {
            d.Cantidad.ToString(),
            Truncate(d.Descripcion, 45),
            $"${d.CuotaUnitario:N2}",
            $"${d.DescuentoBeca:N2}",
            $"${d.ImporteTotal:N2}"
        }).ToList();

        var docData = new ReportDocumentData(
            Title: $"RECIBO OFICIAL DE COBRO #{receipt.NumeroRecibo}",
            Subtitle: $"Fecha: {receipt.FechaOperacion:yyyy-MM-dd HH:mm:ss}  |  Estado: {receipt.Estado}",
            Metadata: new List<string>
            {
                $"Matrícula: {receipt.AlumnoMatricula}  |  Estudiante: {receipt.AlumnoNombre}",
                $"Carrera: {receipt.AlumnoCarrera}  |  Semestre: {receipt.AlumnoSemestre}  |  Turno: {receipt.AlumnoTurno}",
                $"Método de Pago: {receipt.MetodoPago}  |  Cajero: {receipt.CajeroNombre} ({receipt.CajeroUsuario})"
            },
            Headers: headers,
            Rows: rows,
            Totals: new List<(string Label, string Value)>
            {
                ("SUBTOTAL", $"${receipt.Subtotal:N2} MXN"),
                ("DESCUENTO / BECA", $"${receipt.DescuentoTotal:N2} MXN"),
                ("TOTAL COBRADO", $"${receipt.Total:N2} MXN")
            },
            ElaboradoPor: receipt.CajeroNombre,
            RevisadoPor: "Jefe de Recursos Financieros"
        );

        return GenerateFileResult(docData, format, $"Recibo_{receipt.NumeroRecibo}");
    }

    /// <summary>
    /// Generates the final export file result by delegating to the appropriate format exporter.
    /// </summary>
    private static ExportResultDTO GenerateFileResult(ReportDocumentData data, string format, string baseFileName)
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var normalizedFormat = format.Trim().ToLowerInvariant();

        return normalizedFormat switch
        {
            ReportExportFormat.Csv => new ExportResultDTO(
                FileBytes: CsvReportExporter.BuildCsv(data),
                ContentType: "text/csv; charset=utf-8",
                FileName: $"{baseFileName}_{timestamp}.csv"),

            ReportExportFormat.Word => new ExportResultDTO(
                FileBytes: WordReportExporter.BuildWordDocument(data),
                ContentType: "application/msword",
                FileName: $"{baseFileName}_{timestamp}.doc"),

            _ => new ExportResultDTO(
                FileBytes: PdfReportExporter.BuildPdf(data),
                ContentType: "application/pdf",
                FileName: $"{baseFileName}_{timestamp}.pdf")
        };
    }

    /// <summary>
    /// Parses a date string into a <see cref="DateTimeOffset"/>, optionally set to end-of-day.
    /// </summary>
    private static DateTimeOffset? ParseDate(string? dateStr, bool isEndOfDay = false)
    {
        if (string.IsNullOrWhiteSpace(dateStr)) return null;
        if (DateTime.TryParse(dateStr, out var dt))
        {
            if (isEndOfDay)
            {
                dt = dt.Date.AddDays(1).AddTicks(-1);
            }
            return new DateTimeOffset(dt, TimeSpan.Zero);
        }
        return null;
    }

    /// <summary>
    /// Truncates a string to the specified maximum length, appending ellipsis if needed.
    /// </summary>
    private static string Truncate(string val, int maxLen)
    {
        if (string.IsNullOrEmpty(val)) return string.Empty;
        return val.Length <= maxLen ? val : val[..maxLen] + "...";
    }
}
