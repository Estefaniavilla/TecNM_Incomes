using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.Depositos;

/// <summary>
/// Service for 5+5 bank reference analysis.
/// Extracts decoupled logic from CajaService.DesglosarReferenciaAsync().
/// </summary>
public sealed class DepositosService(TecNMDbContext dbContext)
{
    // =========================================================================
    // BANK REFERENCE ANALYSIS (5+5 STRUCTURE AND DETECTION)
    // =========================================================================

    public async Task<DesgloseReferenciaResponseDTO> DesglosarReferenciaAsync(
        string referencia,
        CancellationToken cancellationToken)
    {
        var cleanRef = (referencia ?? string.Empty).Trim().Replace("-", "").Replace(" ", "");

        if (string.IsNullOrWhiteSpace(cleanRef))
        {
            return new DesgloseReferenciaResponseDTO(
                referencia ?? "", "", "", null, null, [], false, "Referencia vacía.");
        }

        string studentCode5 = cleanRef.Length >= 5 ? cleanRef[..5] : cleanRef;
        string conceptCode5 = cleanRef.Length >= 10 ? cleanRef[^5..] : (cleanRef.Length > 5 ? cleanRef[5..] : "");

        AlumnoInfoDTO? detectedStudent = null;
        ConceptoInfoDTO? detectedConcept = null;

        try
        {
            // 1. Locate student by first 5 digits (cuenta_a or enrollment number prefix)
            if (int.TryParse(studentCode5, out var accountNum))
            {
                var student = await dbContext.Alumnos
                    .FirstOrDefaultAsync(a => a.CuentaA == accountNum, cancellationToken);
                if (student != null) detectedStudent = MapToStudentInfoDTO(student);
            }

            if (detectedStudent == null)
            {
                var student = await dbContext.Alumnos
                    .FirstOrDefaultAsync(a => a.Matricula.StartsWith(studentCode5), cancellationToken);
                if (student != null) detectedStudent = MapToStudentInfoDTO(student);
            }

            // 2. Locate concept by last 5 digits (suffix or substring of Clave)
            if (!string.IsNullOrEmpty(conceptCode5))
            {
                var concept = await dbContext.ConceptosCobro
                    .FirstOrDefaultAsync(
                        c => c.Clave.EndsWith(conceptCode5) || c.Clave.Contains(conceptCode5),
                        cancellationToken);

                if (concept != null)
                {
                    detectedConcept = new ConceptoInfoDTO(
                        concept.Id, concept.Clave, concept.Descripcion,
                        concept.CuotaBase, concept.AplicaBeca, concept.Categoria,
                        concept.CuentaReferencia, concept.Orden);
                }
            }

            // 3. Check if the reference was already used in previous receipts
            var trimmedRef = (referencia ?? string.Empty).Trim();
            var previousReceipts = await dbContext.Recibos
                .Include(r => r.Detalles)
                .Where(r => r.ReferenciaBancaria == trimmedRef || r.ReferenciaBancaria == cleanRef)
                .OrderByDescending(r => r.FechaOperacion)
                .ToListAsync(cancellationToken);

            var previousReceiptsDto = previousReceipts.Select(MapToPreviousReceiptDTO).ToList();
            bool isDuplicate = previousReceiptsDto.Count > 0;

            string message = isDuplicate
                ? $"Atención: Esta referencia bancaria ya tiene {previousReceiptsDto.Count} recibo(s) registrado(s) previamente."
                : (detectedStudent != null
                    ? $"Referencia 5+5 identificada exitosamente para {detectedStudent.NombreCompleto}."
                    : "Estructura 5+5 analizada. Verifique los datos del comprobante.");

            return new DesgloseReferenciaResponseDTO(
                trimmedRef,
                studentCode5,
                conceptCode5,
                detectedStudent,
                detectedConcept,
                previousReceiptsDto,
                isDuplicate,
                message);
        }
        catch
        {
            return new DesgloseReferenciaResponseDTO(
                referencia ?? string.Empty,
                studentCode5, conceptCode5,
                null, null, [],
                false, "Error al consultar la base de datos.");
        }
    }

    // =========================================================================
    // INTERNAL HELPERS
    // =========================================================================

    private static AlumnoInfoDTO MapToStudentInfoDTO(Alumno a) =>
        new(a.Matricula, a.NombreCompleto, a.Carrera, a.Semestre, a.Turno,
            a.Estatus, a.TieneBeca, a.PorcentajeBeca, a.IdCarrera,
            a.NumeroFicha, a.CuentaA);

    private static ReciboPrevioDTO MapToPreviousReceiptDTO(Recibo r) =>
        new(r.Id, r.NumeroRecibo, r.FolioAdministrativo, r.FechaOperacion,
            r.AlumnoMatricula, r.AlumnoNombre, r.MetodoPago,
            r.ReferenciaBancaria, r.Total, r.Estado, r.CajeroUsuario,
            r.Detalles.Select(d => new DetalleReciboPrevioDTO(
                d.Id, d.ConceptoId, d.Descripcion, d.Cantidad,
                d.CuotaUnitario, d.DescuentoBeca, d.ImporteTotal,
                d.PeriodoAno)).ToList());
}
