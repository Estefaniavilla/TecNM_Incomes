namespace TecNM.Api.Modules.Depositos;

// =========================================================================
// Deposits Module DTOs — 5+5 Bank Reference Analysis
// =========================================================================

/// <summary>
/// Analysis response for a 10-digit bank reference (5 student + 5 concept).
/// </summary>
public sealed record DesgloseReferenciaResponseDTO(
    string ReferenciaOriginal,
    string CodigoEstudiante5,
    string CodigoConcepto5,
    AlumnoInfoDTO? AlumnoDetectado,
    ConceptoInfoDTO? ConceptoDetectado,
    List<ReciboPrevioDTO> RecibosPrevios,
    bool ReferenciaDuplicada,
    string Mensaje);

/// <summary>
/// Summary information of the student detected from the first 5 digits of the reference.
/// </summary>
public sealed record AlumnoInfoDTO(
    string Matricula,
    string NombreCompleto,
    string Carrera,
    int Semestre,
    string Turno,
    string Estatus,
    bool TieneBeca,
    decimal PorcentajeBeca,
    int? IdCarrera,
    string? NumeroFicha,
    int? CuentaA,
    string? MatriculaPrevia = null);

/// <summary>
/// Summary information of the billing concept detected from the last 5 digits of the reference.
/// </summary>
public sealed record ConceptoInfoDTO(
    Guid Id,
    string Clave,
    string Descripcion,
    decimal CuotaBase,
    bool AplicaBeca,
    string Categoria,
    string? CuentaReferencia,
    int? Orden);

/// <summary>
/// Summary of a previous receipt that used the same bank reference.
/// </summary>
public sealed record ReciboPrevioDTO(
    Guid Id,
    long NumeroRecibo,
    string FolioAdministrativo,
    DateTimeOffset FechaOperacion,
    string AlumnoMatricula,
    string AlumnoNombre,
    string MetodoPago,
    string? ReferenciaBancaria,
    decimal Total,
    string Estado,
    string CajeroUsuario,
    List<DetalleReciboPrevioDTO> Detalles);

/// <summary>
/// Line item detail for a concept within a previous receipt.
/// </summary>
public sealed record DetalleReciboPrevioDTO(
    Guid Id,
    Guid? ConceptoId,
    string Descripcion,
    int Cantidad,
    decimal CuotaUnitario,
    decimal DescuentoBeca,
    decimal ImporteTotal,
    string? PeriodoAno);
