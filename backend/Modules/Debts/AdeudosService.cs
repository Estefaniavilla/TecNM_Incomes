using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;
using TecNM.Api.Hubs;

namespace TecNM.Api.Modules.Debts;

/// <summary>
/// Provides student debt (adeudos), overdue balance calculations, and scholarship/discount operations.
/// </summary>
public sealed class AdeudosService(
    TecNMDbContext dbContext,
    IHubContext<IncomesHub> hubContext)
{
    public async Task<List<AdeudoDetalleDTO>> ConsultarAdeudosGeneralAsync(
        string? matricula,
        string? nombre,
        string? concepto,
        int? periodoId,
        string? estado,
        DateOnly? fechaCorte,
        bool soloVencidos,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Include(a => a.Alumno)
            .Include(a => a.Periodo)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(matricula))
        {
            var normalizedMatricula = matricula.Trim().ToLower();
            var equivalentMatriculas = await dbContext.AlumnoMatriculasHistorial
                .AsNoTracking()
                .Where(h => h.MatriculaPrevia.ToLower().Contains(normalizedMatricula))
                .Select(h => h.MatriculaAlumno.ToLower())
                .Distinct()
                .ToListAsync(cancellationToken);

            query = query.Where(a =>
                a.Matricula.ToLower().Contains(normalizedMatricula)
                || equivalentMatriculas.Contains(a.Matricula.ToLower()));
        }

        if (!string.IsNullOrWhiteSpace(nombre))
        {
            var normalizedName = nombre.Trim().ToLower();
            query = query.Where(a => a.Alumno != null && a.Alumno.NombreCompleto.ToLower().Contains(normalizedName));
        }

        if (!string.IsNullOrWhiteSpace(concepto))
        {
            var normalizedConcept = concepto.Trim().ToLower();
            query = query.Where(a => a.ConceptoCobro.ToLower().Contains(normalizedConcept));
        }

        if (periodoId.HasValue)
        {
            query = query.Where(a => a.IdPeriodo == periodoId.Value);
        }

        if (!string.IsNullOrWhiteSpace(estado))
        {
            var normalizedStatus = estado.Trim().ToUpper();
            query = query.Where(a => a.Estado == normalizedStatus);
        }

        if (fechaCorte.HasValue)
        {
            var cutoffDate = fechaCorte.Value;
            query = query.Where(a => a.FechaLimite == null || a.FechaLimite <= cutoffDate);
        }

        if (soloVencidos)
        {
            query = query.Where(a =>
                (a.Estado == "PENDIENTE" || a.Estado == "PARCIAL")
                && a.FechaLimite != null
                && a.FechaLimite < today);
        }

        var rows = await query
            .OrderBy(a => a.Matricula)
            .ThenBy(a => a.Periodo != null ? a.Periodo.Anio : 0)
            .ToListAsync(cancellationToken);

        return rows.Select(a => ToDetailDto(a, today)).ToList();
    }

    public async Task<List<DeudorFiltroResultadoDTO>> ConsultarDeudoresFechaCorteAsync(
        string? concepto,
        DateOnly? fechaCorte,
        bool quitarPagados,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Include(a => a.Alumno)
            .Include(a => a.Periodo)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(concepto))
        {
            var normalizedConcept = concepto.Trim().ToLower();
            query = query.Where(a => a.ConceptoCobro.ToLower().Contains(normalizedConcept));
        }

        if (fechaCorte.HasValue)
        {
            var cutoffDate = fechaCorte.Value;
            query = query.Where(a => a.FechaLimite == null || a.FechaLimite <= cutoffDate);
        }

        if (quitarPagados)
        {
            query = query.Where(a => a.SaldoPendiente > 0 && a.Estado != "LIQUIDADO");
        }

        var rows = await query
            .OrderBy(a => a.FechaLimite ?? today)
            .ThenBy(a => a.Matricula)
            .ToListAsync(cancellationToken);

        return rows.Select(a => ToDebtorFilterDto(a, today)).ToList();
    }

    public async Task<List<DeudorFiltroResultadoDTO>> ConsultarDeudoresFechaCuentaAsync(
        DateOnly? fecha,
        string? conceptos,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Include(a => a.Alumno)
            .Include(a => a.Periodo)
            .Where(a => a.SaldoPendiente > 0 && a.Estado != "LIQUIDADO");

        if (fecha.HasValue)
        {
            var targetDate = fecha.Value;
            query = query.Where(a => a.FechaLimite == null || a.FechaLimite <= targetDate);
        }

        if (!string.IsNullOrWhiteSpace(conceptos))
        {
            var conceptFilters = conceptos
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.ToLower())
                .ToList();

            if (conceptFilters.Count > 0)
            {
                query = query.Where(a => conceptFilters.Any(c => a.ConceptoCobro.ToLower().Contains(c)));
            }
        }

        var rows = await query
            .OrderBy(a => a.ConceptoCobro)
            .ThenBy(a => a.Matricula)
            .ToListAsync(cancellationToken);

        return rows.Select(a => ToDebtorFilterDto(a, today)).ToList();
    }

    public async Task<List<DeudorFiltroResultadoDTO>> ConsultarDeudoresInscritosAsync(
        string? concepto,
        DateOnly? fecha,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Include(a => a.Alumno)
            .Include(a => a.Periodo)
            .Where(a =>
                a.SaldoPendiente > 0
                && a.Estado != "LIQUIDADO"
                && a.Alumno != null
                && (a.Alumno.Estatus.ToUpper() == "ACTIVO" || a.Alumno.Estatus.ToUpper() == "INSCRITO"));

        if (!string.IsNullOrWhiteSpace(concepto))
        {
            var normalizedConcept = concepto.Trim().ToLower();
            query = query.Where(a => a.ConceptoCobro.ToLower().Contains(normalizedConcept));
        }

        if (fecha.HasValue)
        {
            var targetDate = fecha.Value;
            query = query.Where(a => a.FechaLimite == null || a.FechaLimite <= targetDate);
        }

        var rows = await query
            .OrderBy(a => a.Matricula)
            .ToListAsync(cancellationToken);

        return rows.Select(a => ToDebtorFilterDto(a, today)).ToList();
    }

    public async Task<ResumenSaldosVencidosDTO> CalcularResumenSaldosVencidosAsync(
        int? periodoId,
        DateOnly? fechaReferencia,
        CancellationToken cancellationToken)
    {
        var refDate = fechaReferencia ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var query = dbContext.Adeudos
            .AsNoTracking()
            .Where(a => a.SaldoPendiente > 0 && (a.Estado == "PENDIENTE" || a.Estado == "PARCIAL"));

        if (periodoId.HasValue)
        {
            query = query.Where(a => a.IdPeriodo == periodoId.Value);
        }

        var pendingDebts = await query.ToListAsync(cancellationToken);

        var overdueDebts = pendingDebts.Where(a => a.FechaLimite.HasValue && a.FechaLimite.Value < refDate).ToList();
        var upcomingDebts = pendingDebts.Where(a => !a.FechaLimite.HasValue || a.FechaLimite.Value >= refDate).ToList();

        return new ResumenSaldosVencidosDTO(
            TotalAdeudosPendientes: pendingDebts.Count,
            TotalVencidos: overdueDebts.Count,
            TotalPorVencer: upcomingDebts.Count,
            MontoOriginalTotal: pendingDebts.Sum(a => a.MontoOriginal),
            SaldoPendienteTotal: pendingDebts.Sum(a => a.SaldoPendiente),
            SaldoVencidoTotal: overdueDebts.Sum(a => a.SaldoPendiente),
            SaldoPorVencerTotal: upcomingDebts.Sum(a => a.SaldoPendiente),
            FechaReferencia: refDate);
    }

    public async Task<AdeudoItemDTO> CrearAdeudoAsync(
        CrearAdeudoRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedMatricula = request.Matricula.Trim();
        var student = await dbContext.Alumnos
            .SingleOrDefaultAsync(a => a.Matricula == normalizedMatricula, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el alumno con matrícula {normalizedMatricula}.");

        var period = await dbContext.PeriodosAcademicos
            .SingleOrDefaultAsync(p => p.IdPeriodo == request.IdPeriodo, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el periodo académico {request.IdPeriodo}.");

        if (request.MontoOriginal <= 0)
        {
            throw new InvalidOperationException("El monto original del adeudo debe ser mayor a cero.");
        }

        var entity = new Adeudo
        {
            Matricula = student.Matricula,
            ConceptoCobro = request.ConceptoCobro.Trim().ToUpperInvariant(),
            IdPeriodo = period.IdPeriodo,
            MontoOriginal = request.MontoOriginal,
            SaldoPendiente = request.MontoOriginal,
            FechaLimite = request.FechaLimite,
            Estado = "PENDIENTE",
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Adeudos.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.All.SendAsync(IncomesHub.NotificationMethod, new IncomesRealtimeEvent(
            Type: "DEBT_CREATED",
            Title: "Nuevo adeudo registrado",
            Message: $"Matrícula {entity.Matricula} — {entity.ConceptoCobro}",
            Reference: entity.Matricula,
            Amount: entity.MontoOriginal,
            Timestamp: DateTimeOffset.UtcNow), cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var isOverdue = entity.FechaLimite.HasValue && entity.FechaLimite.Value < today;
        var overdueDays = isOverdue ? today.DayNumber - entity.FechaLimite!.Value.DayNumber : 0;

        return new AdeudoItemDTO(
            entity.IdAdeudo,
            entity.Matricula,
            entity.ConceptoCobro,
            entity.IdPeriodo,
            period.Codigo,
            entity.MontoOriginal,
            entity.SaldoPendiente,
            entity.FechaLimite,
            entity.Estado,
            isOverdue,
            overdueDays);
    }

    public async Task<AdeudoItemDTO> AbonarAdeudoAsync(
        long idAdeudo,
        AbonarAdeudoRequest request,
        CancellationToken cancellationToken)
    {
        if (request.MontoAbono <= 0)
        {
            throw new InvalidOperationException("El monto del abono debe ser mayor a cero.");
        }

        var debt = await dbContext.Adeudos
            .Include(a => a.Periodo)
            .SingleOrDefaultAsync(a => a.IdAdeudo == idAdeudo, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el adeudo {idAdeudo}.");

        debt.SaldoPendiente = Math.Max(0, debt.SaldoPendiente - request.MontoAbono);
        debt.Estado = debt.SaldoPendiente <= 0 ? "LIQUIDADO" : "PARCIAL";

        await dbContext.SaveChangesAsync(cancellationToken);

        await hubContext.Clients.All.SendAsync(IncomesHub.NotificationMethod, new IncomesRealtimeEvent(
            Type: "DEBT_UPDATED",
            Title: debt.Estado == "LIQUIDADO" ? "Adeudo liquidado" : "Abono a adeudo registrado",
            Message: $"Matrícula {debt.Matricula} — {debt.ConceptoCobro} ({debt.Estado})",
            Reference: debt.Matricula,
            Amount: request.MontoAbono,
            Timestamp: DateTimeOffset.UtcNow), cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var isOverdue = (debt.Estado == "PENDIENTE" || debt.Estado == "PARCIAL")
            && debt.FechaLimite.HasValue
            && debt.FechaLimite.Value < today;
        var overdueDays = isOverdue ? today.DayNumber - debt.FechaLimite!.Value.DayNumber : 0;

        return new AdeudoItemDTO(
            debt.IdAdeudo,
            debt.Matricula,
            debt.ConceptoCobro,
            debt.IdPeriodo,
            debt.Periodo?.Codigo ?? "VIGENTE",
            debt.MontoOriginal,
            debt.SaldoPendiente,
            debt.FechaLimite,
            debt.Estado,
            isOverdue,
            overdueDays);
    }

    public async Task<List<BecaDescuentoDTO>> ListarBecasAsync(
        string? matricula,
        int? periodoId,
        bool soloActivas,
        CancellationToken cancellationToken)
    {
        var query = dbContext.BecasDescuentos
            .AsNoTracking()
            .Include(b => b.Alumno)
            .Include(b => b.Periodo)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(matricula))
        {
            var normalizedMatricula = matricula.Trim().ToLower();
            query = query.Where(b => b.Matricula.ToLower().Contains(normalizedMatricula));
        }

        if (periodoId.HasValue)
        {
            query = query.Where(b => b.IdPeriodo == periodoId.Value);
        }

        if (soloActivas)
        {
            query = query.Where(b => b.Activa);
        }

        var rows = await query
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(ToScholarshipDto).ToList();
    }

    public async Task<AplicarBecaResponse> AplicarBecaAsync(
        AplicarBecaRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedMatricula = request.Matricula.Trim();
        var student = await dbContext.Alumnos
            .SingleOrDefaultAsync(a => a.Matricula == normalizedMatricula, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el alumno con matrícula {normalizedMatricula}.");

        var period = await dbContext.PeriodosAcademicos
            .SingleOrDefaultAsync(p => p.IdPeriodo == request.IdPeriodo, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el periodo académico {request.IdPeriodo}.");

        if (request.Porcentaje < 0 || request.Porcentaje > 100)
        {
            throw new InvalidOperationException("El porcentaje de beca debe estar entre 0 y 100.");
        }

        if (request.MontoFijo < 0)
        {
            throw new InvalidOperationException("El monto fijo de descuento no puede ser negativo.");
        }

        var scholarship = new BecaDescuento
        {
            Matricula = student.Matricula,
            IdPeriodo = period.IdPeriodo,
            TipoBeca = string.IsNullOrWhiteSpace(request.TipoBeca) ? "ACADEMICA" : request.TipoBeca.Trim().ToUpperInvariant(),
            Porcentaje = request.Porcentaje,
            MontoFijo = request.MontoFijo,
            Motivo = request.Motivo?.Trim(),
            Activa = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.BecasDescuentos.Add(scholarship);

        // Sync student scholarship flags
        student.TieneBeca = true;
        if (request.Porcentaje > student.PorcentajeBeca)
        {
            student.PorcentajeBeca = request.Porcentaje;
        }

        var updatedDebtsCount = 0;
        var totalDiscount = 0m;

        if (request.RecalcularAdeudosPendientes)
        {
            var pendingDebts = await dbContext.Adeudos
                .Where(a => a.Matricula == student.Matricula
                    && a.IdPeriodo == period.IdPeriodo
                    && a.SaldoPendiente > 0
                    && (a.Estado == "PENDIENTE" || a.Estado == "PARCIAL"))
                .ToListAsync(cancellationToken);

            foreach (var debt in pendingDebts)
            {
                var percentageDiscount = request.Porcentaje > 0
                    ? Math.Round(debt.SaldoPendiente * (request.Porcentaje / 100m), 2, MidpointRounding.AwayFromZero)
                    : 0m;
                var discount = Math.Min(debt.SaldoPendiente, percentageDiscount + request.MontoFijo);

                if (discount > 0)
                {
                    debt.SaldoPendiente = Math.Max(0, debt.SaldoPendiente - discount);
                    debt.Estado = debt.SaldoPendiente <= 0 ? "LIQUIDADO" : "PARCIAL";
                    totalDiscount += discount;
                    updatedDebtsCount++;
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        scholarship.Alumno = student;
        scholarship.Periodo = period;

        return new AplicarBecaResponse(
            ToScholarshipDto(scholarship),
            updatedDebtsCount,
            totalDiscount);
    }

    public async Task<BecaDescuentoDTO> ToggleBecaAsync(long idBeca, CancellationToken cancellationToken)
    {
        var scholarship = await dbContext.BecasDescuentos
            .Include(b => b.Alumno)
            .Include(b => b.Periodo)
            .SingleOrDefaultAsync(b => b.IdBeca == idBeca, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la beca {idBeca}.");

        scholarship.Activa = !scholarship.Activa;

        if (scholarship.Alumno != null)
        {
            var otherActiveScholarships = await dbContext.BecasDescuentos
                .Where(b => b.Matricula == scholarship.Matricula && b.IdBeca != scholarship.IdBeca && b.Activa)
                .ToListAsync(cancellationToken);

            var allActiveScholarships = scholarship.Activa ? [.. otherActiveScholarships, scholarship] : otherActiveScholarships;
            scholarship.Alumno.TieneBeca = allActiveScholarships.Count > 0;
            scholarship.Alumno.PorcentajeBeca = allActiveScholarships.Count > 0 ? allActiveScholarships.Max(x => x.Porcentaje) : 0m;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ToScholarshipDto(scholarship);
    }

    private static AdeudoDetalleDTO ToDetailDto(Adeudo debt, DateOnly today)
    {
        var isPending = debt.Estado == "PENDIENTE" || debt.Estado == "PARCIAL";
        var isOverdue = isPending && debt.FechaLimite.HasValue && debt.FechaLimite.Value < today;
        var overdueDays = isOverdue ? today.DayNumber - debt.FechaLimite!.Value.DayNumber : 0;

        return new AdeudoDetalleDTO(
            debt.IdAdeudo,
            debt.Matricula,
            debt.Alumno?.NombreCompleto ?? "Sin Nombre",
            debt.Alumno?.Carrera ?? "Sin Carrera",
            debt.Alumno?.Estatus ?? "ACTIVO",
            debt.ConceptoCobro,
            debt.IdPeriodo,
            debt.Periodo?.Codigo ?? "N/D",
            debt.Periodo?.Anio ?? (short)today.Year,
            debt.Periodo?.Ciclo ?? "PRIMAVERA",
            debt.MontoOriginal,
            debt.SaldoPendiente,
            debt.FechaLimite,
            debt.Estado,
            isOverdue,
            overdueDays);
    }

    private static DeudorFiltroResultadoDTO ToDebtorFilterDto(Adeudo debt, DateOnly today)
    {
        var isPending = debt.Estado == "PENDIENTE" || debt.Estado == "PARCIAL";
        var isOverdue = isPending && debt.FechaLimite.HasValue && debt.FechaLimite.Value < today;

        return new DeudorFiltroResultadoDTO(
            debt.IdAdeudo,
            debt.Matricula,
            debt.Alumno?.NombreCompleto ?? "Sin Nombre",
            debt.Alumno?.Carrera ?? "Sin Carrera",
            debt.ConceptoCobro,
            debt.Periodo?.Codigo ?? "N/D",
            debt.FechaLimite,
            debt.MontoOriginal,
            debt.SaldoPendiente,
            debt.Estado,
            isOverdue);
    }

    private static BecaDescuentoDTO ToScholarshipDto(BecaDescuento scholarship) =>
        new(
            scholarship.IdBeca,
            scholarship.Matricula,
            scholarship.Alumno?.NombreCompleto ?? "Sin Nombre",
            scholarship.IdPeriodo,
            scholarship.Periodo?.Codigo ?? "VIGENTE",
            scholarship.TipoBeca,
            scholarship.Porcentaje,
            scholarship.MontoFijo,
            scholarship.Motivo,
            scholarship.Activa);
}
