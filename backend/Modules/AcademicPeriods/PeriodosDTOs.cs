using System.ComponentModel.DataAnnotations;

namespace TecNM.Api.Modules.AcademicPeriods;

/// <summary>
/// Data Transfer Object representing an academic term / period (Ciclo Escolar).
/// </summary>
public sealed record PeriodoDTO(
    int IdPeriodo,
    string Codigo,
    string? Descripcion,
    short Anio,
    string Ciclo,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo);

/// <summary>
/// Request payload to create a new academic period.
/// </summary>
public sealed record CrearPeriodoRequest(
    [Required(ErrorMessage = "El código de periodo (ej. 2026-1) es obligatorio.")]
    [StringLength(20, MinimumLength = 4, ErrorMessage = "El código debe tener entre 4 y 20 caracteres.")]
    string Codigo,

    [StringLength(100)]
    string? Descripcion,

    [Range(2000, 2100, ErrorMessage = "El año debe estar entre 2000 y 2100.")]
    short Anio,

    [Required(ErrorMessage = "El ciclo (ej. PRIMAVERA, OTONO, VERANO) es obligatorio.")]
    [StringLength(30)]
    string Ciclo,

    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo = true);

/// <summary>
/// Request payload to update an existing academic period.
/// </summary>
public sealed record ActualizarPeriodoRequest(
    [Required(ErrorMessage = "El código de periodo es obligatorio.")]
    [StringLength(20, MinimumLength = 4)]
    string Codigo,

    [StringLength(100)]
    string? Descripcion,

    [Range(2000, 2100)]
    short Anio,

    [Required]
    [StringLength(30)]
    string Ciclo,

    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo);
