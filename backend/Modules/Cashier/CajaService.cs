using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.Cashier;

public sealed class CajaService(
    TecNMDbContext dbContext)
{
    // =========================================================================
    // 1. STUDENT MANAGEMENT AND SEARCH (INCLUDING ENROLLMENT HISTORY)
    // =========================================================================

    public async Task<List<AlumnoDTO>> BuscarAlumnosAsync(string? query, CancellationToken cancellationToken)
    {
        var searchTerm = query?.Trim().ToLowerInvariant() ?? string.Empty;

        try
        {
            // 1. Search in active students
            var students = await dbContext.Alumnos
                .Where(a => string.IsNullOrEmpty(searchTerm)
                    || a.Matricula.ToLower().Contains(searchTerm)
                    || a.NombreCompleto.ToLower().Contains(searchTerm)
                    || (a.NumeroFicha != null && a.NumeroFicha.ToLower().Contains(searchTerm)))
                .Take(20)
                .Select(a => ToAlumnoDTO(a, null))
                .ToListAsync(cancellationToken);

            // 2. If the query is specific, also search in prior enrollment history
            if (!string.IsNullOrEmpty(searchTerm))
            {
                var historicalRecords = await dbContext.AlumnoMatriculasHistorial
                    .Include(h => h.Alumno)
                    .Where(h => h.MatriculaPrevia.ToLower().Contains(searchTerm))
                    .Take(10)
                    .ToListAsync(cancellationToken);

                foreach (var record in historicalRecords)
                {
                    if (record.Alumno != null && students.All(a => a.Matricula != record.Alumno.Matricula))
                    {
                        students.Add(ToAlumnoDTO(record.Alumno, record.MatriculaPrevia));
                    }
                }
            }

            if (students.Count != 0 || !string.IsNullOrEmpty(searchTerm))
            {
                return students;
            }
        }
        catch
        {
            // Fallback to seed catalog
        }

        return GetSeedStudents()
            .Where(a => string.IsNullOrEmpty(searchTerm)
                || a.Matricula.ToLower().Contains(searchTerm)
                || a.NombreCompleto.ToLower().Contains(searchTerm))
            .Take(20)
            .ToList();
    }

    public async Task<AlumnoDTO?> GetAlumnoAsync(string matricula, CancellationToken cancellationToken)
    {
        var normalized = matricula.Trim();

        try
        {
            // Look up by current enrollment number
            var student = await dbContext.Alumnos
                .SingleOrDefaultAsync(a => a.Matricula == normalized, cancellationToken);

            if (student is not null)
            {
                return ToAlumnoDTO(student, null);
            }

            // Check if it matches a prior enrollment number
            var historyEntry = await dbContext.AlumnoMatriculasHistorial
                .Include(h => h.Alumno)
                .FirstOrDefaultAsync(h => h.MatriculaPrevia == normalized, cancellationToken);

            if (historyEntry?.Alumno is not null)
            {
                return ToAlumnoDTO(historyEntry.Alumno, historyEntry.MatriculaPrevia);
            }
        }
        catch
        {
            // Fallback
        }

        return GetSeedStudents()
            .SingleOrDefault(a => a.Matricula.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<List<AlumnoDTO>> ListarAlumnosAsync(
        string? carrera,
        int? semestre,
        string? estatus,
        CancellationToken cancellationToken)
    {
        try
        {
            var query = dbContext.Alumnos.AsQueryable();

            if (!string.IsNullOrWhiteSpace(carrera))
            {
                query = query.Where(a => a.Carrera == carrera.Trim());
            }

            if (semestre.HasValue)
            {
                query = query.Where(a => a.Semestre == semestre.Value);
            }

            if (!string.IsNullOrWhiteSpace(estatus))
            {
                query = query.Where(a => a.Estatus == estatus.Trim());
            }

            return await query
                .OrderBy(a => a.Carrera)
                .ThenBy(a => a.NombreCompleto)
                .Select(a => ToAlumnoDTO(a, null))
                .ToListAsync(cancellationToken);
        }
        catch
        {
            return GetSeedStudents();
        }
    }

    // =========================================================================
    // 2. ENROLLMENT HISTORY (ENROLLMENT CHANGES AND PRIOR RECORDS)
    // =========================================================================

    public async Task<List<MatriculaHistorialDTO>> GetHistorialMatriculasAsync(
        string matricula,
        CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.AlumnoMatriculasHistorial
                .Include(h => h.Periodo)
                .Where(h => h.MatriculaAlumno == matricula.Trim() || h.MatriculaPrevia == matricula.Trim())
                .OrderByDescending(h => h.FechaRegistro)
                .Select(h => new MatriculaHistorialDTO(
                    h.IdHistorial,
                    h.MatriculaAlumno,
                    h.MatriculaPrevia,
                    h.Periodo != null ? h.Periodo.Codigo : null,
                    h.FechaRegistro,
                    h.MotivoCambio))
                .ToListAsync(cancellationToken);
        }
        catch
        {
            return [];
        }
    }

    public async Task<AlumnoDTO> CambiarMatriculaAsync(
        string matriculaActual,
        CambiarMatriculaRequest req,
        string responsibleUser,
        CancellationToken cancellationToken)
    {
        var current = matriculaActual.Trim();
        var newEnrollment = req.NuevaMatricula.Trim();

        if (string.Equals(current, newEnrollment, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("La nueva matrícula no puede ser idéntica a la matrícula actual.");
        }

        var student = await dbContext.Alumnos
            .SingleOrDefaultAsync(a => a.Matricula == current, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró al alumno con matrícula '{current}'.");

        var alreadyExists = await dbContext.Alumnos
            .AnyAsync(a => a.Matricula == newEnrollment, cancellationToken);
        if (alreadyExists)
        {
            throw new InvalidOperationException($"La matrícula '{newEnrollment}' ya se encuentra registrada en el sistema.");
        }

        // Record in enrollment history
        var historyEntry = new AlumnoMatriculaHistorial
        {
            MatriculaAlumno = newEnrollment,
            MatriculaPrevia = current,
            IdPeriodo = req.IdPeriodo,
            FechaRegistro = DateTimeOffset.UtcNow,
            MotivoCambio = $"{req.MotivoCambio} (Registrado por: {responsibleUser})"
        };

        // Create new student instance with the new enrollment number and transfer data
        var updatedStudent = new Alumno
        {
            Matricula = newEnrollment,
            NombreCompleto = student.NombreCompleto,
            Nombres = student.Nombres,
            Apellidos = student.Apellidos,
            Sexo = student.Sexo,
            IdCarrera = student.IdCarrera,
            Carrera = student.Carrera,
            Semestre = student.Semestre,
            Turno = student.Turno,
            NumeroFicha = student.NumeroFicha,
            CuentaA = student.CuentaA,
            Estatus = student.Estatus,
            TieneBeca = student.TieneBeca,
            PorcentajeBeca = student.PorcentajeBeca,
            CreatedAt = student.CreatedAt
        };

        dbContext.Alumnos.Add(updatedStudent);

        // Update references in receipts, debts, and scholarships
        var receipts = await dbContext.Recibos
            .Where(r => r.AlumnoMatricula == current)
            .ToListAsync(cancellationToken);
        foreach (var r in receipts) r.AlumnoMatricula = newEnrollment;

        var debts = await dbContext.Adeudos
            .Where(a => a.Matricula == current)
            .ToListAsync(cancellationToken);
        foreach (var a in debts) a.Matricula = newEnrollment;

        var scholarships = await dbContext.BecasDescuentos
            .Where(b => b.Matricula == current)
            .ToListAsync(cancellationToken);
        foreach (var b in scholarships) b.Matricula = newEnrollment;

        dbContext.Alumnos.Remove(student);
        dbContext.AlumnoMatriculasHistorial.Add(historyEntry);

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToAlumnoDTO(updatedStudent, current);
    }

    // =========================================================================
    // 3. DEBTS AND SCHOLARSHIPS -> Decoupled to AdeudosService
    // =========================================================================

    // =========================================================================
    // 4. DISTINCTION: USER ACCOUNTS (EMPLOYEES) -> Decoupled to TecNM.Api.Modules.Employees.EmpleadosService
    // =========================================================================

    // Accounting accounts -> Decoupled to TecNM.Api.Modules.Cuentas.CuentasService

    // =========================================================================
    // 5. BANK REFERENCE ANALYSIS -> Decoupled to TecNM.Api.Modules.Deposits.DepositosService
    // =========================================================================

    // =========================================================================
    // 6. ACADEMIC CATALOGS AND BILLING CONCEPTS
    // =========================================================================

    public async Task<List<CarreraDTO>> GetCarrerasAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.Carreras
                .Where(c => c.Activo)
                .OrderBy(c => c.Abreviatura)
                .Select(c => new CarreraDTO(c.IdCarrera, c.Abreviatura, c.NombreCarrera, c.Titulo, c.Activo))
                .ToListAsync(cancellationToken);
        }
        catch
        {
            return
            [
                new(67, "Ing. Industrial", "INGENIERIA INDUSTRIAL", "INGENIERO INDUSTRIAL", true),
                new(65, "Ing. Mecánica", "INGENIERIA MECANICA", "INGENIERO MECANICO", true),
                new(68, "Ing. Electrónica", "INGENIERIA ELECTRONICA", "INGENIERO ELECTRONICO", true),
                new(69, "Ing. Informática", "INGENIERIA INFORMATICA", "INGENIERO INFORMATICO", true),
                new(70, "Ing. Gestión Emp.", "INGENIERIA EN GESTION EMPRESARIAL", "INGENIERO EN GESTION EMPRESARIAL", true),
                new(71, "Ing. Energías Renovables", "INGENIERIA EN ENERGIAS RENOVABLES", "INGENIERO EN ENERGIAS RENOVABLES", true),
                new(74, "Ing. Mecatrónica", "INGENIERIA MECATRONICA", "INGENIERO MECATRONICO", true),
                new(64, "Lic. Informática", "LICENCIATURA EN INFORMATICA", "LICENCIADO EN INFORMATICA", true)
            ];
        }
    }

    // Academic Periods -> Decoupled to TecNM.Api.Modules.AcademicPeriods.PeriodosService

    // Billing Concepts -> Decoupled to TecNM.Api.Modules.BillingConcepts.ConceptoCobroService

    // =========================================================================
    // 7. RECEIPT ISSUANCE AND CANCELLATION
    // =========================================================================

    public async Task<ReciboResponse> CrearReciboAsync(
        CrearReciboRequest request,
        string cajeroUsuario,
        string cajeroNombre,
        bool esPrevio,
        CancellationToken cancellationToken)
    {
        if (request.Detalles == null || request.Detalles.Count == 0)
        {
            throw new ArgumentException("El recibo debe contener al menos una partida de cobro.");
        }

        // Determine operation date (automatic by default, or manually justified)
        var operationDate = request.FechaOperacion ?? DateTimeOffset.UtcNow;

        var subtotal = request.Detalles.Sum(d => d.Cantidad * d.CuotaUnitario);
        var discountTotal = request.Detalles.Sum(d => d.DescuentoBeca);
        var total = request.Detalles.Sum(d => d.ImporteTotal);

        var receiptNumber = await GenerateNextReceiptNumberAsync(cancellationToken);
        var administrativeFolio = $"FOL-{operationDate:yyyy-MM}-{receiptNumber}";

        var receipt = new Recibo
        {
            NumeroRecibo = receiptNumber,
            FolioAdministrativo = administrativeFolio,
            FechaOperacion = operationDate,
            FechaEfectivaPago = operationDate,
            AlumnoMatricula = request.Matricula.Trim(),
            AlumnoNombre = request.NombreCompleto.Trim(),
            AlumnoCarrera = request.Carrera.Trim(),
            AlumnoSemestre = request.Semestre,
            AlumnoTurno = request.Turno.Trim(),
            MetodoPago = request.MetodoPago.Trim().ToUpperInvariant(),
            ReferenciaBancaria = request.ReferenciaBancaria?.Trim(),
            CuentaBancaria = request.CuentaBancaria?.Trim(),
            FechaBancaria = request.FechaBancaria,
            Subtotal = subtotal,
            DescuentoTotal = discountTotal,
            Total = total,
            Status = 1,
            Estado = esPrevio ? "PREVIO" : "REGISTRADO",
            TipoRecibo = esPrevio ? "PREVIO" : "DEFINITIVO",
            CajeroUsuario = cajeroUsuario,
            CajeroNombre = cajeroNombre,
            MotivoCancelacion = !string.IsNullOrWhiteSpace(request.JustificacionFecha) ? $"[Fecha Justificada: {request.JustificacionFecha}]" : null
        };

        foreach (var item in request.Detalles)
        {
            receipt.Detalles.Add(new DetalleRecibo
            {
                ConceptoId = item.ConceptoId,
                Descripcion = item.Descripcion.Trim(),
                Cantidad = item.Cantidad,
                CuotaUnitario = item.CuotaUnitario,
                DescuentoBeca = item.DescuentoBeca,
                ImporteTotal = item.ImporteTotal,
                PeriodoAno = item.PeriodoAno ?? $"{operationDate.Year}-1"
            });
        }

        // Generate accounting movement
        receipt.Movimientos.Add(new MovimientoPago
        {
            FormaPago = receipt.MetodoPago,
            ReferenciaBancaria = receipt.ReferenciaBancaria ?? "0",
            Monto = receipt.Total,
            FechaMovimiento = operationDate,
            CajeroUsuario = cajeroUsuario
        });

        dbContext.Recibos.Add(receipt);

        // If definitive payment, verify and amortize matching student debts
        if (!esPrevio)
        {
            foreach (var lineItem in request.Detalles)
            {
                var debt = await dbContext.Adeudos
                    .FirstOrDefaultAsync(a => a.Matricula == receipt.AlumnoMatricula
                        && a.ConceptoCobro.ToLower().Contains(lineItem.Descripcion.ToLower())
                        && a.Estado != "LIQUIDADO", cancellationToken);

                if (debt != null)
                {
                    debt.SaldoPendiente = Math.Max(0, debt.SaldoPendiente - lineItem.ImporteTotal);
                    if (debt.SaldoPendiente <= 0)
                    {
                        debt.Estado = "LIQUIDADO";
                    }
                    else
                    {
                        debt.Estado = "PARCIAL";
                    }
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToReciboResponse(receipt);
    }

    public async Task<ReciboResponse> CancelarReciboAsync(
        Guid id,
        string motivo,
        string cajeroUsuario,
        CancellationToken cancellationToken)
    {
        var cleanReason = motivo?.Trim() ?? string.Empty;
        if (cleanReason.Length < 5)
        {
            throw new ArgumentException("El motivo de cancelación debe contener al menos 5 caracteres formales.");
        }

        var receipt = await dbContext.Recibos
            .Include(r => r.Detalles)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el recibo especificado.");

        if (receipt.Estado == "CANCELADO")
        {
            throw new InvalidOperationException("El recibo ya se encuentra cancelado.");
        }

        receipt.Estado = "CANCELADO";
        receipt.Status = 0;
        receipt.MotivoCancelacion = $"{cleanReason} (Cancelado por: {cajeroUsuario})";
        receipt.FechaCancelacion = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToReciboResponse(receipt);
    }

    public async Task<ReciboResponse?> GetReciboByNumeroAsync(long numero, CancellationToken cancellationToken)
    {
        var receipt = await dbContext.Recibos
            .Include(r => r.Detalles)
            .SingleOrDefaultAsync(r => r.NumeroRecibo == numero, cancellationToken);

        return receipt is not null ? ToReciboResponse(receipt) : null;
    }

    public async Task<List<ReciboResponse>> GetRecibosRecientesAsync(int limite, CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.Recibos
                .Include(r => r.Detalles)
                .OrderByDescending(r => r.NumeroRecibo)
                .Take(limite)
                .Select(r => ToReciboResponse(r))
                .ToListAsync(cancellationToken);
        }
        catch
        {
            return [];
        }
    }

    // =========================================================================
    // 8. DAILY CLOSING, LEDGERS, AND REPORTS FOR MODALS
    // =========================================================================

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

    public async Task<List<ReporteReciboDetalladoDTO>> GetReporteDetalladoAsync(CancellationToken cancellationToken)
    {
        try
        {
            var allReceipts = await dbContext.Recibos
                .Include(r => r.Detalles)
                .OrderByDescending(r => r.FechaOperacion)
                .ToListAsync(cancellationToken);

            var rows = new List<ReporteReciboDetalladoDTO>();
            foreach (var r in allReceipts)
            {
                foreach (var d in r.Detalles)
                {
                    rows.Add(new ReporteReciboDetalladoDTO(
                        r.Id,
                        r.NumeroRecibo,
                        r.FolioAdministrativo,
                        r.FechaOperacion,
                        r.AlumnoMatricula,
                        r.AlumnoNombre,
                        r.AlumnoCarrera,
                        r.AlumnoSemestre,
                        r.AlumnoTurno,
                        d.Descripcion,
                        d.Cantidad,
                        d.CuotaUnitario,
                        d.DescuentoBeca,
                        d.ImporteTotal,
                        r.Total,
                        r.MetodoPago,
                        r.ReferenciaBancaria,
                        r.Estado,
                        r.CajeroUsuario,
                        r.CajeroNombre));
                }
            }

            return rows;
        }
        catch
        {
            return [];
        }
    }

    public async Task<PolizaIngresoResumenDTO> GetPolizaResumenAsync(string? fechaStr, CancellationToken cancellationToken)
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
            var lineItems = await dbContext.DetallesRecibo
                .Include(d => d.Recibo)
                .Include(d => d.Concepto)
                .Where(d => d.Recibo != null && d.Recibo.FechaOperacion >= startOfDay && d.Recibo.FechaOperacion <= endOfDay && d.Recibo.Estado != "CANCELADO")
                .ToListAsync(cancellationToken);

            var grouped = lineItems
                .GroupBy(d => new
                {
                    Cuenta = d.Concepto != null ? d.Concepto.Clave : "5200-001-002",
                    Concepto = d.Descripcion
                })
                .Select(g => new PolizaIngresoFilaDTO(
                    g.Key.Cuenta,
                    g.Key.Concepto,
                    g.Sum(x => x.Cantidad),
                    g.Sum(x => x.ImporteTotal)))
                .OrderBy(f => f.Cuenta)
                .ToList();

            var grandTotal = grouped.Sum(f => f.Total);
            return new PolizaIngresoResumenDTO(date.ToString("yyyy-MM-dd"), grandTotal, grouped);
        }
        catch
        {
            return new PolizaIngresoResumenDTO(date.ToString("yyyy-MM-dd"), 0, []);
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

    // =========================================================================
    // INTERNAL HELPERS
    // =========================================================================

    private async Task<long> GenerateNextReceiptNumberAsync(CancellationToken cancellationToken)
    {
        try
        {
            var currentMax = await dbContext.Recibos.MaxAsync(r => (long?)r.NumeroRecibo, cancellationToken);
            return (currentMax ?? 128450) + 1;
        }
        catch
        {
            return 128451;
        }
    }

    private static AlumnoDTO ToAlumnoDTO(Alumno a, string? matriculaPrevia)
    {
        return new AlumnoDTO(
            a.Matricula,
            a.NombreCompleto,
            a.Carrera,
            a.Semestre,
            a.Turno,
            a.Estatus,
            a.TieneBeca,
            a.PorcentajeBeca,
            a.IdCarrera,
            a.NumeroFicha,
            a.CuentaA,
            matriculaPrevia);
    }

    private static ReciboResponse ToReciboResponse(Recibo r)
    {
        return new ReciboResponse(
            r.Id,
            r.NumeroRecibo,
            r.FolioAdministrativo,
            r.FechaOperacion,
            r.AlumnoMatricula,
            r.AlumnoNombre,
            r.AlumnoCarrera,
            r.AlumnoSemestre,
            r.AlumnoTurno,
            r.MetodoPago,
            r.ReferenciaBancaria,
            r.CuentaBancaria,
            r.FechaBancaria,
            r.Subtotal,
            r.DescuentoTotal,
            r.Total,
            r.Estado,
            r.MotivoCancelacion,
            r.FechaCancelacion,
            r.CajeroUsuario,
            r.CajeroNombre,
            r.Detalles.Select(d => new DetalleItemResponse(
                d.Id,
                d.ConceptoId,
                d.Descripcion,
                d.Cantidad,
                d.CuotaUnitario,
                d.DescuentoBeca,
                d.ImporteTotal,
                d.PeriodoAno)).ToList());
    }

    private static List<ConceptoCobro> GetSeedConcepts()
    {
        return
        [
            new() { Id = Guid.Parse("6e7b3668-dac4-4791-bc05-e81ccf0dea9d"), Clave = "5200-001-002-004", Descripcion = "INSCRIPCION SEM. AGO 2012-ENERO 2013", CuotaBase = 1700.00m, AplicaBeca = true, Categoria = "Inscripción", Orden = 1, IsActive = true },
            new() { Id = Guid.Parse("230eaa2a-f8d5-41e9-adaf-f538585d9741"), Clave = "INSC-VIG", Descripcion = "Pago de Inscripción (Periodo Vigente 2026)", CuotaBase = 2600.00m, AplicaBeca = true, Categoria = "Inscripción", Orden = 6, IsActive = true },
            new() { Id = Guid.Parse("42ce4c37-f5ce-49dd-8fc8-a7276d3c12d8"), Clave = "KARD", Descripcion = "KARDEX OFICIAL", CuotaBase = 150.00m, AplicaBeca = false, Categoria = "Constancias", Orden = 30, IsActive = true },
            new() { Id = Guid.Parse("1efdec3b-4f6f-4aba-92d9-abeadeb76275"), Clave = "VERA", Descripcion = "Curso de Verano (Por Asignatura)", CuotaBase = 1200.00m, AplicaBeca = false, Categoria = "Cursos", Orden = 32, IsActive = true },
        ];
    }

    private static List<AlumnoDTO> GetSeedStudents()
    {
        return
        [
            new("23050243", "ORTEGON HERNANDEZ KLEBER", "Ing. Industrial", 4, "Matutino", "Inscrito", false, 0.00m, 67, "F-2023-243", 23050),
            new("23050118", "GARCIA ZAVALA LUIS FERNANDO", "Ing. Mecatrónica", 3, "Matutino", "Inscrito", false, 0.00m, 74, "F-2023-118", 23051),
            new("22050890", "LOPEZ SANCHEZ MARIANA", "Ing. Gestión Emp.", 6, "Matutino", "Inscrito", true, 50.00m, 70, "F-2022-890", 22050),
            new("G2605048", "MARTINEZ SILVA MARIA JOSE", "Ing. Gestión Emp.", 1, "Matutino", "Inscrito", false, 0.00m, 70, "F-2026-001", 24468),
        ];
    }
}
