using Microsoft.AspNetCore.Mvc;

namespace TecNM.Api.Modules.AcademicPeriods;

/// <summary>
/// RESTful Controller for managing institutional academic periods (Ciclos Escolares).
/// Supports dual routing for standard /api/periodos and legacy /api/caja/periodos.
/// </summary>
[ApiController]
[Route("api/periodos")]
[Produces("application/json")]
public sealed class PeriodosController(PeriodosService periodosService) : ControllerBase
{
    /// <summary>
    /// Retrieves all academic periods.
    /// Dual-mapped to /api/caja/periodos for cashier window compatibility.
    /// </summary>
    [HttpGet]
    [HttpGet("/api/caja/periodos")]
    [ProducesResponseType(typeof(List<PeriodoDTO>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PeriodoDTO>>> GetPeriodos(CancellationToken cancellationToken)
    {
        var periods = await periodosService.GetPeriodosAsync(cancellationToken);
        return Ok(periods);
    }

    /// <summary>
    /// Retrieves the currently active academic period.
    /// </summary>
    [HttpGet("activo")]
    [ProducesResponseType(typeof(PeriodoDTO), StatusCodes.Status200OK)]
    public async Task<ActionResult<PeriodoDTO>> GetActivo(CancellationToken cancellationToken)
    {
        var period = await periodosService.GetActivoAsync(cancellationToken);
        return Ok(period);
    }

    /// <summary>
    /// Retrieves an academic period by ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PeriodoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoDTO>> GetById([FromRoute] int id, CancellationToken cancellationToken)
    {
        var period = await periodosService.GetByIdAsync(id, cancellationToken);
        if (period is null)
        {
            return NotFound(new { message = $"Periodo con ID '{id}' no encontrado." });
        }

        return Ok(period);
    }

    /// <summary>
    /// Creates a new academic period.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(PeriodoDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PeriodoDTO>> CrearPeriodo(
        [FromBody] CrearPeriodoRequest req,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var period = await periodosService.CrearPeriodoAsync(req, cancellationToken);
            return Created($"/api/periodos/{period.IdPeriodo}", period);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Updates an existing academic period.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(PeriodoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoDTO>> ActualizarPeriodo(
        [FromRoute] int id,
        [FromBody] ActualizarPeriodoRequest req,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var updated = await periodosService.ActualizarPeriodoAsync(id, req, cancellationToken);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Toggles the active/inactive state of a period.
    /// </summary>
    [HttpPatch("{id:int}/toggle")]
    [ProducesResponseType(typeof(PeriodoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoDTO>> ToggleActivo(
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await periodosService.ToggleActivoAsync(id, cancellationToken);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
