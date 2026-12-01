using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.AccountingPolicies;

/// <summary>
/// Domain service encapsulating daily and period-based revenue policy calculation,
/// accounting journal aggregations, and detailed audit reports.
/// </summary>
public sealed class PolizasService(
    TecNMDbContext dbContext,
    ILogger<PolizasService> logger)
{
    /// <summary>
    /// Calculates daily revenue policy grouped by accounting account code and concept.
    /// Excludes cancelled receipts to ensure accurate financial closing.
    /// </summary>
    public async Task<PolizaIngresoResumenDTO> GetPolizaDiariaResumenAsync(
        string? dateStr,
        CancellationToken cancellationToken = default)
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(dateStr) && DateOnly.TryParse(dateStr, out var parsedDate))
        {
            targetDate = parsedDate;
        }

        var startOffset = new DateTimeOffset(targetDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var endOffset = new DateTimeOffset(targetDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        try
        {
            var lineItems = await dbContext.DetallesRecibo
                .AsNoTracking()
                .Include(d => d.Recibo)
                .Include(d => d.Concepto)
                .Where(d => d.Recibo != null
                    && d.Recibo.FechaOperacion >= startOffset
                    && d.Recibo.FechaOperacion <= endOffset
                    && d.Recibo.Estado != "CANCELADO")
                .ToListAsync(cancellationToken);

            var groupedRows = GroupByAccountAndConcept(lineItems);
            var grandTotal = groupedRows.Sum(f => f.Total);
            var totalReceipts = lineItems.Select(d => d.ReciboId).Distinct().Count();

            return new PolizaIngresoResumenDTO(
                Fecha: targetDate.ToString("yyyy-MM-dd"),
                TotalGeneral: grandTotal,
                Filas: groupedRows,
                TotalRecibos: totalReceipts);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error generating daily revenue policy for date '{Date}'", targetDate);
            throw;
        }
    }

    /// <summary>
    /// Calculates period revenue policy for a date range (start date to end date).
    /// Provides both account-level summary and transaction breakdown.
    /// Powers ModalPolizaIngresoPeriodo.vue.
    /// </summary>
    public async Task<PolizaPeriodoResumenDTO> GetPolizaPeriodoResumenAsync(
        string? startDateStr,
        string? endDateStr,
        string? accountFilter,
        CancellationToken cancellationToken = default)
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7));
        if (!string.IsNullOrWhiteSpace(startDateStr) && DateOnly.TryParse(startDateStr, out var parsedStart))
        {
            startDate = parsedStart;
        }

        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(endDateStr) && DateOnly.TryParse(endDateStr, out var parsedEnd))
        {
            endDate = parsedEnd;
        }

        var startOffset = new DateTimeOffset(startDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var endOffset = new DateTimeOffset(endDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        try
        {
            var query = dbContext.DetallesRecibo
                .AsNoTracking()
                .Include(d => d.Recibo)
                .Include(d => d.Concepto)
                .Where(d => d.Recibo != null
                    && d.Recibo.FechaOperacion >= startOffset
                    && d.Recibo.FechaOperacion <= endOffset
                    && d.Recibo.Estado != "CANCELADO");

            if (!string.IsNullOrWhiteSpace(accountFilter))
            {
                var normalizedAccount = accountFilter.Trim();
                query = query.Where(d => d.Concepto != null && d.Concepto.Clave == normalizedAccount);
            }

            var lineItems = await query.ToListAsync(cancellationToken);

            // Group line items by accounting account code and concept
            var groupedRows = GroupByAccountAndConcept(lineItems);

            // Build chronological transaction detail list
            var transactions = lineItems
                .OrderBy(d => d.Recibo!.FechaOperacion)
                .Select(d => new PolizaPeriodoFilaDTO(
                    Fecha: DateOnly.FromDateTime(d.Recibo!.FechaOperacion.LocalDateTime),
                    Folio: d.Recibo!.FolioAdministrativo,
                    Cuenta: d.Concepto != null ? d.Concepto.Clave : "5200-001-002",
                    Concepto: d.Descripcion,
                    Importe: d.ImporteTotal,
                    MetodoPago: d.Recibo!.MetodoPago,
                    Cajero: d.Recibo!.CajeroUsuario))
                .ToList();

            var grandTotal = groupedRows.Sum(f => f.Total);
            var totalReceipts = lineItems.Select(d => d.ReciboId).Distinct().Count();

            return new PolizaPeriodoResumenDTO(
                FechaInicio: startDate.ToString("yyyy-MM-dd"),
                FechaFin: endDate.ToString("yyyy-MM-dd"),
                TotalGeneral: grandTotal,
                TotalRecibos: totalReceipts,
                AgrupadoPorCuenta: groupedRows,
                DetalleTransacciones: transactions);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error generating period revenue policy between '{Start}' and '{End}'", startDate, endDate);
            throw;
        }
    }

    /// <summary>
    /// Retrieves detailed line items across receipts for the official printable ledger.
    /// Supports optional filtering by date range, payment method, account/concept, and free-text query.
    /// Matches the endpoint consumed by ModalPolizaIngresos.vue (/caja/reportes/detallado).
    /// </summary>
    public async Task<List<ReporteReciboDetalladoDTO>> GetMovimientosPolizaDetalladoAsync(
        string? startDateStr = null,
        string? endDateStr = null,
        string? paymentMethod = null,
        string? searchQuery = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = dbContext.Recibos
                .AsNoTracking()
                .Include(r => r.Detalles)
                .ThenInclude(d => d.Concepto)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(startDateStr) && DateOnly.TryParse(startDateStr, out var parsedStart))
            {
                var startOffset = new DateTimeOffset(parsedStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                query = query.Where(r => r.FechaOperacion >= startOffset);
            }

            if (!string.IsNullOrWhiteSpace(endDateStr) && DateOnly.TryParse(endDateStr, out var parsedEnd))
            {
                var endOffset = new DateTimeOffset(parsedEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
                query = query.Where(r => r.FechaOperacion <= endOffset);
            }

            if (!string.IsNullOrWhiteSpace(paymentMethod) && !paymentMethod.Equals("TODAS", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedMethod = paymentMethod.Trim().ToUpperInvariant();
                query = query.Where(r => r.MetodoPago.ToUpper().Contains(normalizedMethod));
            }

            var receipts = await query
                .OrderByDescending(r => r.FechaOperacion)
                .ToListAsync(cancellationToken);

            var searchLower = searchQuery?.Trim().ToLowerInvariant();
            var result = new List<ReporteReciboDetalladoDTO>();

            foreach (var receipt in receipts)
            {
                foreach (var detail in receipt.Detalles)
                {
                    if (!string.IsNullOrWhiteSpace(searchLower))
                    {
                        var accountCode = detail.Concepto?.Clave?.ToLowerInvariant() ?? string.Empty;
                        var description = detail.Descripcion.ToLowerInvariant();
                        var studentName = receipt.AlumnoNombre.ToLowerInvariant();
                        var enrollmentId = receipt.AlumnoMatricula.ToLowerInvariant();
                        var folio = receipt.FolioAdministrativo.ToLowerInvariant();

                        if (!accountCode.Contains(searchLower)
                            && !description.Contains(searchLower)
                            && !studentName.Contains(searchLower)
                            && !enrollmentId.Contains(searchLower)
                            && !folio.Contains(searchLower))
                        {
                            continue;
                        }
                    }

                    result.Add(new ReporteReciboDetalladoDTO(
                        ReciboId: receipt.Id,
                        NumeroRecibo: receipt.NumeroRecibo,
                        FolioAdministrativo: receipt.FolioAdministrativo,
                        FechaOperacion: receipt.FechaOperacion,
                        AlumnoMatricula: receipt.AlumnoMatricula,
                        AlumnoNombre: receipt.AlumnoNombre,
                        AlumnoCarrera: receipt.AlumnoCarrera,
                        AlumnoSemestre: receipt.AlumnoSemestre,
                        AlumnoTurno: receipt.AlumnoTurno,
                        ConceptoDetalle: detail.Descripcion,
                        Cantidad: detail.Cantidad,
                        CuotaUnitario: detail.CuotaUnitario,
                        DescuentoBeca: detail.DescuentoBeca,
                        ImporteRenglon: detail.ImporteTotal,
                        TotalRecibo: receipt.Total,
                        MetodoPago: receipt.MetodoPago,
                        ReferenciaBancaria: receipt.ReferenciaBancaria,
                        EstadoRecibo: receipt.Estado,
                        CajeroUsuario: receipt.CajeroUsuario));
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving detailed policy ledger movements.");
            throw;
        }
    }

    /// <summary>
    /// Performs official daily closing of cash register operations and policy generation.
    /// </summary>
    public async Task<CierrePolizaResponseDTO> CerrarPolizaDiariaAsync(
        CierrePolizaRequestDTO request,
        string cashierUser,
        CancellationToken cancellationToken = default)
    {
        var summary = await GetPolizaDiariaResumenAsync(request.Fecha.ToString("yyyy-MM-dd"), cancellationToken);
        var policyFolio = $"POL-{request.Fecha:yyyyMMdd}-01";

        logger.LogInformation("Daily policy closed for '{Date}' with Folio '{Folio}', Total: {Total}, User: '{User}'",
            request.Fecha, policyFolio, summary.TotalGeneral, cashierUser);

        return new CierrePolizaResponseDTO(
            Id: Guid.NewGuid(),
            FolioPoliza: policyFolio,
            Fecha: request.Fecha,
            Total: summary.TotalGeneral,
            TotalRecibos: summary.TotalRecibos,
            GeneradoPor: cashierUser,
            FechaCierre: DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Aggregates receipt line items by accounting account code and concept description.
    /// </summary>
    private static List<PolizaIngresoFilaDTO> GroupByAccountAndConcept(List<DetalleRecibo> lineItems)
    {
        return lineItems
            .GroupBy(d => new
            {
                AccountCode = d.Concepto != null && !string.IsNullOrWhiteSpace(d.Concepto.Clave)
                    ? d.Concepto.Clave
                    : "5200-001-002",
                Concept = d.Descripcion
            })
            .Select(g => new PolizaIngresoFilaDTO(
                Cuenta: g.Key.AccountCode,
                Concepto: g.Key.Concept,
                Cantidad: g.Sum(x => x.Cantidad),
                Total: g.Sum(x => x.ImporteTotal)))
            .OrderBy(f => f.Cuenta)
            .ThenBy(f => f.Concepto)
            .ToList();
    }
}
