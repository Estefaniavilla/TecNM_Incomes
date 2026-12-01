namespace TecNM.Api.Modules.Cashier;

// =============================================================================
// 1. Academic Catalogs
// =============================================================================

public sealed record CarreraDTO(
    int IdCarrera,
    string Carrera,
    string NombreCarrera,
    string? Titulo,
    bool Activo);

public sealed record PeriodoDTO(
    int IdPeriodo,
    string Codigo,
    string? Descripcion,
    short Anio,
    string Ciclo,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo);

// =============================================================================
// 2. Students and Enrollment Numbers
// =============================================================================

public sealed record AlumnoDTO(
    string Matricula,
    string NombreCompleto,
    string Carrera,
    int Semestre,
    string Turno,
    string Estatus,
    bool TieneBeca,
    decimal PorcentajeBeca,
    int? IdCarrera = null,
    string? NumeroFicha = null,
    int? CuentaA = null,
    string? MatriculaPrevia = null);

public sealed record MatriculaHistorialDTO(
    long IdHistorial,
    string MatriculaAlumno,
    string MatriculaPrevia,
    string? PeriodoCodigo,
    DateTimeOffset FechaRegistro,
    string? MotivoCambio);

public sealed record CambiarMatriculaRequest(
    string NuevaMatricula,
    string MotivoCambio,
    int? IdPeriodo = null);

// =============================================================================
// 3. Debts and Scholarships -> Decoupled to TecNM.Api.Modules.Debts
// =============================================================================

// =============================================================================
// 4. User Accounts (Employees) -> Decoupled to TecNM.Api.Modules.Employees
// =============================================================================

// Accounting accounts -> Decoupled to TecNM.Api.Modules.Cuentas

public sealed record ConceptoDTO(
    Guid Id,
    string Clave,
    string Descripcion,
    decimal CuotaBase,
    bool AplicaBeca,
    string Categoria,
    string? CuentaReferencia = null,
    int? Orden = null);

// =============================================================================
// 5. Bank Reference Analysis and Breakdown (5+5)
// =============================================================================

public sealed record DesgloseReferenciaDTO(
    string ReferenciaOriginal,
    string CodigoEstudiante5,
    string CodigoConcepto5,
    AlumnoDTO? AlumnoDetectado,
    ConceptoDTO? ConceptoDetectado,
    List<ReciboResponse> RecibosPrevios,
    bool ReferenciaDuplicada,
    string Mensaje);

// =============================================================================
// 6. Receipts, Collections, and Cancellation
// =============================================================================

public sealed record DetalleItemRequest(
    Guid? ConceptoId,
    string Descripcion,
    int Cantidad,
    decimal CuotaUnitario,
    decimal DescuentoBeca,
    decimal ImporteTotal,
    string? PeriodoAno);

public sealed record CrearReciboRequest(
    string Matricula,
    string NombreCompleto,
    string Carrera,
    int Semestre,
    string Turno,
    string MetodoPago,
    string? ReferenciaBancaria,
    string? CuentaBancaria,
    DateTimeOffset? FechaBancaria,
    List<DetalleItemRequest> Detalles,
    DateTimeOffset? FechaOperacion = null,
    string? JustificacionFecha = null);

public sealed record DetalleItemResponse(
    Guid Id,
    Guid? ConceptoId,
    string Descripcion,
    int Cantidad,
    decimal CuotaUnitario,
    decimal DescuentoBeca,
    decimal ImporteTotal,
    string? PeriodoAno);

public sealed record ReciboResponse(
    Guid Id,
    long NumeroRecibo,
    string FolioAdministrativo,
    DateTimeOffset FechaOperacion,
    string AlumnoMatricula,
    string AlumnoNombre,
    string AlumnoCarrera,
    int AlumnoSemestre,
    string AlumnoTurno,
    string MetodoPago,
    string? ReferenciaBancaria,
    string? CuentaBancaria,
    DateTimeOffset? FechaBancaria,
    decimal Subtotal,
    decimal DescuentoTotal,
    decimal Total,
    string Estado,
    string? MotivoCancelacion,
    DateTimeOffset? FechaCancelacion,
    string CajeroUsuario,
    string CajeroNombre,
    List<DetalleItemResponse> Detalles);

public sealed record CancelarReciboRequest(
    string Motivo);

// =============================================================================
// 7. Daily Closing, Ledgers, and Specialized Reports
// =============================================================================

public sealed record CorteCajaResponse(
    DateOnly Fecha,
    decimal TotalEfectivo,
    decimal TotalBanco,
    decimal TotalRecaudado,
    int TotalRecibosEmitidos,
    int TotalRecibosCancelados);

public sealed record ReporteReciboDetalladoDTO(
    Guid ReciboId,
    long NumeroRecibo,
    string FolioAdministrativo,
    DateTimeOffset FechaOperacion,
    string AlumnoMatricula,
    string AlumnoNombre,
    string AlumnoCarrera,
    int AlumnoSemestre,
    string AlumnoTurno,
    string ConceptoDetalle,
    int Cantidad,
    decimal CuotaUnitario,
    decimal DescuentoBeca,
    decimal ImporteRenglon,
    decimal TotalRecibo,
    string MetodoPago,
    string? ReferenciaBancaria,
    string EstadoRecibo,
    string CajeroUsuario,
    string CajeroNombre);

public sealed record PolizaIngresoFilaDTO(
    string Cuenta,
    string Concepto,
    int Cantidad,
    decimal Total);

public sealed record PolizaIngresoResumenDTO(
    string Fecha,
    decimal TotalGeneral,
    List<PolizaIngresoFilaDTO> Filas);

public sealed record ReporteIngresoFilaDTO(
    string Folio,
    string Concepto,
    string Nombre,
    decimal Total,
    string Estatus);

public sealed record ReporteIngresoResumenDTO(
    string Fecha,
    decimal TotalGeneral,
    List<ReporteIngresoFilaDTO> Filas);

public sealed record ReporteVeranoItemDTO(
    string ReciboNo,
    string Matricula,
    string Alumno,
    string Concepto,
    decimal Cuota,
    string Fecha);

public sealed record ReporteVeranoResumenDTO(
    string FechaInicio,
    string FechaFin,
    string Concepto,
    decimal CuotaUnitario,
    int TotalRegistros,
    decimal TotalRecaudado,
    List<ReporteVeranoItemDTO> Registros);
