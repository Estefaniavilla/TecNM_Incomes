using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TecNM.Api.Modules.Depositos;

/// <summary>
/// Controller for analyzing bank deposits and references.
/// Exposes its own routes (/api/depositos) and maintains compatibility
/// with the legacy Caja route (/api/caja/referencias/desglosar).
/// </summary>
[ApiController]
[Route("api/depositos")]
[Authorize]
public sealed class DepositosController(DepositosService depositosService) : ControllerBase
{
    // =========================================================================
    // 5+5 Bank Reference Analysis
    // =========================================================================

    /// <summary>
    /// Analyzes a 10-digit bank reference (5+5 structure).
    /// The first 5 digits identify the student, and the last 5 identify the billing concept.
    /// Also detects whether the reference already has previous receipts (duplicate).
    /// </summary>
    [HttpGet("referencias/desglosar")]
    [HttpGet("/api/caja/referencias/desglosar")]   // Legacy alias for frontend compatibility
    public async Task<ActionResult<DesgloseReferenciaResponseDTO>> DesglosarReferencia(
        [FromQuery] string referencia,
        CancellationToken cancellationToken)
    {
        var breakdown = await depositosService.DesglosarReferenciaAsync(referencia, cancellationToken);
        return Ok(breakdown);
    }
}
