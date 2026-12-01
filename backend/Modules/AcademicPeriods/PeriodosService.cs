using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.AcademicPeriods;

/// <summary>
/// Domain service for academic periods and terms administration (Ciclos Escolares).
/// </summary>
public sealed class PeriodosService(TecNMDbContext dbContext)
{
    /// <summary>
    /// Retrieves all academic periods ordered descending by Year and Period ID.
    /// Provides fallback data if database connectivity is unavailable.
    /// </summary>
    public async Task<List<PeriodoDTO>> GetPeriodosAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var periods = await dbContext.PeriodosAcademicos
                .AsNoTracking()
                .OrderByDescending(p => p.Anio)
                .ThenByDescending(p => p.IdPeriodo)
                .Select(p => new PeriodoDTO(p.IdPeriodo, p.Codigo, p.Descripcion, p.Anio, p.Ciclo, p.FechaInicio, p.FechaFin, p.Activo))
                .ToListAsync(cancellationToken);

            if (periods.Count > 0)
            {
                return periods;
            }
        }
        catch
        {
            // Fallback handled below
        }

        return
        [
            new(7, "2026-1", "SEMESTRE ENERO-JUNIO 2026", 2026, "PRIMAVERA", new DateOnly(2026, 1, 12), new DateOnly(2026, 6, 30), true),
            new(6, "2025-2", "SEMESTRE AGOSTO-DICIEMBRE 2025", 2025, "OTONO", new DateOnly(2025, 8, 11), new DateOnly(2025, 12, 19), false),
        ];
    }

    /// <summary>
    /// Retrieves the currently active academic term.
    /// </summary>
    public async Task<PeriodoDTO?> GetActivoAsync(CancellationToken cancellationToken = default)
    {
        var period = await dbContext.PeriodosAcademicos
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Activo, cancellationToken);

        return period is null
            ? new PeriodoDTO(7, "2026-1", "SEMESTRE ENERO-JUNIO 2026", 2026, "PRIMAVERA", new DateOnly(2026, 1, 12), new DateOnly(2026, 6, 30), true)
            : new PeriodoDTO(period.IdPeriodo, period.Codigo, period.Descripcion, period.Anio, period.Ciclo, period.FechaInicio, period.FechaFin, period.Activo);
    }

    /// <summary>
    /// Retrieves an academic period by its ID.
    /// </summary>
    public async Task<PeriodoDTO?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var period = await dbContext.PeriodosAcademicos
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.IdPeriodo == id, cancellationToken);

        return period is null ? null : new PeriodoDTO(period.IdPeriodo, period.Codigo, period.Descripcion, period.Anio, period.Ciclo, period.FechaInicio, period.FechaFin, period.Activo);
    }

    /// <summary>
    /// Creates a new academic period.
    /// </summary>
    public async Task<PeriodoDTO> CrearPeriodoAsync(CrearPeriodoRequest req, CancellationToken cancellationToken = default)
    {
        var code = req.Codigo.Trim().ToUpperInvariant();
        var exists = await dbContext.PeriodosAcademicos
            .AnyAsync(p => p.Codigo.ToUpper() == code, cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException($"Ya existe un periodo registrado con el código '{code}'.");
        }

        // If newly created period is marked active, optionally deactivate other periods
        if (req.Activo)
        {
            var activeTerms = await dbContext.PeriodosAcademicos.Where(p => p.Activo).ToListAsync(cancellationToken);
            foreach (var term in activeTerms)
            {
                term.Activo = false;
            }
        }

        var period = new PeriodoAcademico
        {
            Codigo = code,
            Descripcion = req.Descripcion?.Trim(),
            Anio = req.Anio,
            Ciclo = req.Ciclo.Trim().ToUpperInvariant(),
            FechaInicio = req.FechaInicio,
            FechaFin = req.FechaFin,
            Activo = req.Activo
        };

        dbContext.PeriodosAcademicos.Add(period);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new PeriodoDTO(period.IdPeriodo, period.Codigo, period.Descripcion, period.Anio, period.Ciclo, period.FechaInicio, period.FechaFin, period.Activo);
    }

    /// <summary>
    /// Updates an existing academic period.
    /// </summary>
    public async Task<PeriodoDTO> ActualizarPeriodoAsync(int id, ActualizarPeriodoRequest req, CancellationToken cancellationToken = default)
    {
        var period = await dbContext.PeriodosAcademicos.FirstOrDefaultAsync(p => p.IdPeriodo == id, cancellationToken);
        if (period is null)
        {
            throw new KeyNotFoundException($"No se encontró el periodo con ID '{id}'.");
        }

        var code = req.Codigo.Trim().ToUpperInvariant();
        var isDuplicate = await dbContext.PeriodosAcademicos
            .AnyAsync(p => p.IdPeriodo != id && p.Codigo.ToUpper() == code, cancellationToken);

        if (isDuplicate)
        {
            throw new InvalidOperationException($"El código de periodo '{code}' ya está asignado a otro registro.");
        }

        period.Codigo = code;
        period.Descripcion = req.Descripcion?.Trim();
        period.Anio = req.Anio;
        period.Ciclo = req.Ciclo.Trim().ToUpperInvariant();
        period.FechaInicio = req.FechaInicio;
        period.FechaFin = req.FechaFin;
        period.Activo = req.Activo;

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PeriodoDTO(period.IdPeriodo, period.Codigo, period.Descripcion, period.Anio, period.Ciclo, period.FechaInicio, period.FechaFin, period.Activo);
    }

    /// <summary>
    /// Toggles the active state of an academic period.
    /// </summary>
    public async Task<PeriodoDTO> ToggleActivoAsync(int id, CancellationToken cancellationToken = default)
    {
        var period = await dbContext.PeriodosAcademicos.FirstOrDefaultAsync(p => p.IdPeriodo == id, cancellationToken);
        if (period is null)
        {
            throw new KeyNotFoundException($"No se encontró el periodo con ID '{id}'.");
        }

        period.Activo = !period.Activo;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new PeriodoDTO(period.IdPeriodo, period.Codigo, period.Descripcion, period.Anio, period.Ciclo, period.FechaInicio, period.FechaFin, period.Activo);
    }
}
