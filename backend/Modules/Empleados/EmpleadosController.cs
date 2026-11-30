using Microsoft.AspNetCore.Mvc;

namespace TecNM.Api.Modules.Empleados;

/// <summary>
/// RESTful Controller providing HTTP endpoints for employee and cashier staff management.
/// Supports dual-routing for standard /api/empleados and backward compatibility /api/caja/empleados.
/// </summary>
[ApiController]
[Route("api/empleados")]
[Produces("application/json")]
public sealed class EmpleadosController(EmpleadosService empleadosService) : ControllerBase
{
    /// <summary>
    /// Retrieves the list of all registered employees (cashiers and administrators).
    /// </summary>
    [HttpGet]
    [HttpGet("/api/caja/empleados")]
    [ProducesResponseType(typeof(List<EmpleadoDTO>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<EmpleadoDTO>>> ListarEmpleados(CancellationToken cancellationToken)
    {
        var empleados = await empleadosService.ListarEmpleadosAsync(cancellationToken);
        return Ok(empleados);
    }

    /// <summary>
    /// Retrieves a single employee by their unique ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(EmpleadoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmpleadoDTO>> GetById([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        var empleado = await empleadosService.GetByIdAsync(id, cancellationToken);
        if (empleado is null)
        {
            return NotFound(new { message = $"Empleado con ID '{id}' no encontrado." });
        }

        return Ok(empleado);
    }

    /// <summary>
    /// Registers a new cashier or institutional employee with secure password hashing.
    /// </summary>
    [HttpPost]
    [HttpPost("/api/caja/empleados")]
    [ProducesResponseType(typeof(EmpleadoDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmpleadoDTO>> CrearEmpleado(
        [FromBody] CrearEmpleadoRequest req,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var empleado = await empleadosService.CrearEmpleadoAsync(req, cancellationToken);
            return Created($"/api/empleados/{empleado.Id}", empleado);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Updates an existing employee's details, role, or credentials.
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EmpleadoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmpleadoDTO>> ActualizarEmpleado(
        [FromRoute] Guid id,
        [FromBody] ActualizarEmpleadoRequest req,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var actualizado = await empleadosService.ActualizarEmpleadoAsync(id, req, cancellationToken);
            return Ok(actualizado);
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
    /// Toggles the active/inactive state of an employee account.
    /// </summary>
    [HttpPatch("{id:guid}/toggle-status")]
    [ProducesResponseType(typeof(EmpleadoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmpleadoDTO>> ToggleStatus(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var actualizado = await empleadosService.ToggleStatusAsync(id, cancellationToken);
            return Ok(actualizado);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Deletes an employee account or deactivates it if receipt transaction history exists.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EliminarEmpleado(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var hardDeleted = await empleadosService.EliminarEmpleadoAsync(id, cancellationToken);
            if (!hardDeleted)
            {
                return Ok(new
                {
                    message = "El empleado cuenta con historial de recibos emitidos y fue desactivado de forma segura en lugar de eliminarse permanentemente."
                });
            }

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
