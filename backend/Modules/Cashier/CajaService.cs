using Microsoft.EntityFrameworkCore;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.Cashier;

/// <summary>
/// Legacy Cashier service retaining only daily summary and modal report queries
/// (all other domain workflows have been decoupled to dedicated modules).
/// </summary>
public sealed class CajaService(TecNMDbContext dbContext)
{
    public async Task<CorteCajaResponse> GetCorteDiarioAsync(
        DateOnly? fecha,
        string? cajeroUsuario,
        CancellationToken cancellationToken)
    {
        var filterDate = fecha ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var startOfDay = new DateTimeOffset(filterDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var endOfDay = new DateTimeOffset(filterDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        try
        {
            var query = dbContext.Recibos
                .Include(r => r.Movimientos)
                .Where(r => r.FechaOperacion >= startOfDay && r.FechaOperacion <= endOfDay);

            if (!string.IsNullOrWhiteSpace(cajeroUsuario))
            {
                query = query.Where(r => r.CajeroUsuario == cajeroUsuario);
            }

            var receipts = await query.ToListAsync(cancellationToken);

            var totalCash = receipts
                .Where(r => r.Estado != "CANCELADO" && r.MetodoPago == "EFECTIVO")
                .Sum(r => r.Total);

            var totalBank = receipts
                .Where(r => r.Estado != "CANCELADO" && r.MetodoPago != "EFECTIVO")
                .Sum(r => r.Total);

            return new CorteCajaResponse(
                filterDate,
                totalCash,
                totalBank,
                totalCash + totalBank,
                receipts.Count,
                receipts.Count(r => r.Estado == "CANCELADO"));
        }
        catch
        {
            return new CorteCajaResponse(filterDate, 0, 0, 0, 0, 0);
        }
    }

    public async Task<ReporteIngresoResumenDTO> GetReporteIngresosAsync(string? fechaStr, CancellationToken cancellationToken)
    {
        DateOnly date = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(fechaStr) && DateOnly.TryParse(fechaStr, out var parsed))
        {
            date = parsed;
        }

        var startOfDay = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var endOfDay = new DateTimeOffset(date.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        try
        {
            var receipts = await dbContext.Recibos
                .Include(r => r.Detalles)
                .Where(r => r.FechaOperacion >= startOfDay && r.FechaOperacion <= endOfDay)
                .OrderBy(r => r.NumeroRecibo)
                .ToListAsync(cancellationToken);

            var rows = receipts.Select(r => new ReporteIngresoFilaDTO(
                r.FolioAdministrativo,
                r.Detalles.FirstOrDefault()?.Descripcion ?? "Pago de Servicios",
                r.AlumnoNombre,
                r.Total,
                r.Estado)).ToList();

            var grandTotal = rows.Where(f => f.Estatus != "CANCELADO").Sum(f => f.Total);
            return new ReporteIngresoResumenDTO(date.ToString("yyyy-MM-dd"), grandTotal, rows);
        }
        catch
        {
            return new ReporteIngresoResumenDTO(date.ToString("yyyy-MM-dd"), 0, []);
        }
    }

    public async Task<ReporteVeranoResumenDTO> GetReporteVeranoAsync(
        string? inicioStr,
        string? finStr,
        string? concepto,
        CancellationToken cancellationToken)
    {
        var conceptFilter = concepto?.Trim().ToLower() ?? "verano";

        try
        {
            var query = dbContext.DetallesRecibo
                .Include(d => d.Recibo)
                .Where(d => d.Recibo != null && (d.Descripcion.ToLower().Contains("verano") || d.Descripcion.ToLower().Contains(conceptFilter)));

            if (DateTimeOffset.TryParse(inicioStr, out var startDate))
            {
                query = query.Where(d => d.Recibo!.FechaOperacion >= startDate);
            }

            if (DateTimeOffset.TryParse(finStr, out var endDate))
            {
                query = query.Where(d => d.Recibo!.FechaOperacion <= endDate);
            }

            var lineItems = await query
                .OrderBy(d => d.Recibo!.NumeroRecibo)
                .ToListAsync(cancellationToken);

            var records = lineItems.Select(d => new ReporteVeranoItemDTO(
                d.Recibo!.FolioAdministrativo,
                d.Recibo!.AlumnoMatricula,
                d.Recibo!.AlumnoNombre,
                d.Descripcion,
                d.ImporteTotal,
                d.Recibo!.FechaOperacion.ToString("yyyy-MM-dd"))).ToList();

            var unitFee = lineItems.FirstOrDefault()?.CuotaUnitario ?? 1200.00m;
            var totalCollected = records.Sum(r => r.Cuota);

            return new ReporteVeranoResumenDTO(
                inicioStr ?? "",
                finStr ?? "",
                concepto ?? "Curso de Verano",
                unitFee,
                records.Count,
                totalCollected,
                records);
        }
        catch
        {
            return new ReporteVeranoResumenDTO(inicioStr ?? "", finStr ?? "", concepto ?? "Curso de Verano", 1200, 0, 0, []);
        }
    }
}
