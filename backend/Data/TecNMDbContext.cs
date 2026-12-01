using Microsoft.EntityFrameworkCore;
using TecNM.Api.Core.Entities;

namespace TecNM.Api.Data;

public sealed class TecNMDbContext(DbContextOptions<TecNMDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Carrera> Carreras => Set<Carrera>();
    public DbSet<PeriodoAcademico> PeriodosAcademicos => Set<PeriodoAcademico>();
    public DbSet<Alumno> Alumnos => Set<Alumno>();
    public DbSet<AlumnoMatriculaHistorial> AlumnoMatriculasHistorial => Set<AlumnoMatriculaHistorial>();
    public DbSet<BecaDescuento> BecasDescuentos => Set<BecaDescuento>();
    public DbSet<Adeudo> Adeudos => Set<Adeudo>();
    public DbSet<ConceptoCobro> ConceptosCobro => Set<ConceptoCobro>();
    public DbSet<Folio> Folios => Set<Folio>();
    public DbSet<PolizaIngreso> PolizasIngreso => Set<PolizaIngreso>();
    public DbSet<Recibo> Recibos => Set<Recibo>();
    public DbSet<DetalleRecibo> DetallesRecibo => Set<DetalleRecibo>();
    public DbSet<MovimientoPago> MovimientosPago => Set<MovimientoPago>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // 1. Users Mapping
        var user = modelBuilder.Entity<User>();
        user.ToTable("users");
        user.HasKey(item => item.Id).HasName("pk_users");
        user.HasIndex(item => item.Username).IsUnique().HasDatabaseName("uq_users_username");
        user.HasIndex(item => item.Email).IsUnique().HasDatabaseName("uq_users_email");

        user.Property(item => item.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        user.Property(item => item.Username).HasColumnName("username").HasMaxLength(64).IsRequired();
        user.Property(item => item.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
        user.Property(item => item.Password).HasColumnName("password").HasMaxLength(512).IsRequired();
        user.Property(item => item.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        user.Property(item => item.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        user.Property(item => item.IsActive).HasColumnName("is_active").IsRequired();
        user.Property(item => item.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        // 2. Academic Programs (Carreras) Mapping
        var career = modelBuilder.Entity<Carrera>();
        career.ToTable("carreras");
        career.HasKey(c => c.IdCarrera).HasName("pk_carreras");
        career.Property(c => c.IdCarrera).HasColumnName("id_carrera").ValueGeneratedNever();
        career.Property(c => c.Abreviatura).HasColumnName("carrera").HasMaxLength(50).IsRequired();
        career.Property(c => c.NombreCarrera).HasColumnName("nombre_carrera").HasMaxLength(150).IsRequired();
        career.Property(c => c.Titulo).HasColumnName("titulo").HasMaxLength(150);
        career.Property(c => c.Activo).HasColumnName("activo").HasDefaultValue(true);

        // 3. Academic Periods Mapping
        var period = modelBuilder.Entity<PeriodoAcademico>();
        period.ToTable("periodos_academicos");
        period.HasKey(p => p.IdPeriodo).HasName("pk_periodos_academicos");
        period.Property(p => p.IdPeriodo).HasColumnName("id_periodo").ValueGeneratedOnAdd();
        period.Property(p => p.Codigo).HasColumnName("codigo").HasMaxLength(30).IsRequired();
        period.Property(p => p.Descripcion).HasColumnName("descripcion").HasMaxLength(150);
        period.Property(p => p.Anio).HasColumnName("anio").IsRequired();
        period.Property(p => p.Ciclo).HasColumnName("ciclo").HasMaxLength(20).IsRequired();
        period.Property(p => p.FechaInicio).HasColumnName("fecha_inicio");
        period.Property(p => p.FechaFin).HasColumnName("fecha_fin");
        period.Property(p => p.Activo).HasColumnName("activo").HasDefaultValue(true);

        // 4. Students (Alumnos) Mapping
        var student = modelBuilder.Entity<Alumno>();
        student.ToTable("alumnos");
        student.HasKey(a => a.Matricula).HasName("pk_alumnos");
        student.Property(a => a.Matricula).HasColumnName("matricula").HasMaxLength(20).IsRequired();
        student.Property(a => a.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(160).IsRequired();
        student.Property(a => a.Nombres).HasColumnName("nombres").HasMaxLength(100);
        student.Property(a => a.Apellidos).HasColumnName("apellidos").HasMaxLength(100);
        student.Property(a => a.Sexo).HasColumnName("sexo").HasMaxLength(1);
        student.Property(a => a.IdCarrera).HasColumnName("id_carrera");
        student.Property(a => a.Carrera).HasColumnName("carrera").HasMaxLength(100).IsRequired();
        student.Property(a => a.Semestre).HasColumnName("semestre").IsRequired();
        student.Property(a => a.Turno).HasColumnName("turno").HasMaxLength(20).IsRequired();
        student.Property(a => a.NumeroFicha).HasColumnName("numero_ficha").HasMaxLength(30);
        student.Property(a => a.CuentaA).HasColumnName("cuenta_a");
        student.Property(a => a.Estatus).HasColumnName("estatus").HasMaxLength(30).IsRequired();
        student.Property(a => a.TieneBeca).HasColumnName("tiene_beca").IsRequired();
        student.Property(a => a.PorcentajeBeca).HasColumnName("porcentaje_beca").HasPrecision(5, 2).IsRequired();
        student.Property(a => a.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        student.HasOne(a => a.CarreraRef)
            .WithMany()
            .HasForeignKey(a => a.IdCarrera)
            .OnDelete(DeleteBehavior.SetNull);

        // 5. Enrollment ID (Matricula) History Mapping
        var matriculaHistory = modelBuilder.Entity<AlumnoMatriculaHistorial>();
        matriculaHistory.ToTable("alumno_matriculas_historial");
        matriculaHistory.HasKey(h => h.IdHistorial).HasName("pk_alumno_matriculas_historial");
        matriculaHistory.Property(h => h.IdHistorial).HasColumnName("id_historial").ValueGeneratedOnAdd();
        matriculaHistory.Property(h => h.MatriculaAlumno).HasColumnName("matricula_alumno").HasMaxLength(20).IsRequired();
        matriculaHistory.Property(h => h.MatriculaPrevia).HasColumnName("matricula_previa").HasMaxLength(30).IsRequired();
        matriculaHistory.Property(h => h.IdPeriodo).HasColumnName("id_periodo");
        matriculaHistory.Property(h => h.FechaRegistro).HasColumnName("fecha_registro").HasDefaultValueSql("CURRENT_TIMESTAMP");
        matriculaHistory.Property(h => h.MotivoCambio).HasColumnName("motivo_cambio");

        matriculaHistory.HasOne(h => h.Alumno)
            .WithMany()
            .HasForeignKey(h => h.MatriculaAlumno)
            .OnDelete(DeleteBehavior.Cascade);

        matriculaHistory.HasOne(h => h.Periodo)
            .WithMany()
            .HasForeignKey(h => h.IdPeriodo)
            .OnDelete(DeleteBehavior.SetNull);

        // 6. Scholarships and Discounts Mapping
        var scholarship = modelBuilder.Entity<BecaDescuento>();
        scholarship.ToTable("becas_descuentos");
        scholarship.HasKey(b => b.IdBeca).HasName("pk_becas_descuentos");
        scholarship.Property(b => b.IdBeca).HasColumnName("id_beca").ValueGeneratedOnAdd();
        scholarship.Property(b => b.Matricula).HasColumnName("matricula").HasMaxLength(20).IsRequired();
        scholarship.Property(b => b.IdPeriodo).HasColumnName("id_periodo").IsRequired();
        scholarship.Property(b => b.TipoBeca).HasColumnName("tipo_beca").HasMaxLength(50).IsRequired();
        scholarship.Property(b => b.Porcentaje).HasColumnName("porcentaje").HasPrecision(5, 2);
        scholarship.Property(b => b.MontoFijo).HasColumnName("monto_fijo").HasPrecision(12, 4);
        scholarship.Property(b => b.Motivo).HasColumnName("motivo").HasMaxLength(250);
        scholarship.Property(b => b.Activa).HasColumnName("activa").HasDefaultValue(true);
        scholarship.Property(b => b.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        scholarship.HasOne(b => b.Alumno)
            .WithMany()
            .HasForeignKey(b => b.Matricula)
            .OnDelete(DeleteBehavior.Cascade);

        scholarship.HasOne(b => b.Periodo)
            .WithMany()
            .HasForeignKey(b => b.IdPeriodo)
            .OnDelete(DeleteBehavior.Restrict);

        // 7. Student Debts (Adeudos) Mapping
        var debt = modelBuilder.Entity<Adeudo>();
        debt.ToTable("adeudos");
        debt.HasKey(a => a.IdAdeudo).HasName("pk_adeudos");
        debt.Property(a => a.IdAdeudo).HasColumnName("id_adeudo").ValueGeneratedOnAdd();
        debt.Property(a => a.Matricula).HasColumnName("matricula").HasMaxLength(20).IsRequired();
        debt.Property(a => a.ConceptoCobro).HasColumnName("concepto_cobro").HasMaxLength(100).IsRequired();
        debt.Property(a => a.IdPeriodo).HasColumnName("id_periodo").IsRequired();
        debt.Property(a => a.MontoOriginal).HasColumnName("monto_original").HasPrecision(12, 4).IsRequired();
        debt.Property(a => a.SaldoPendiente).HasColumnName("saldo_pendiente").HasPrecision(12, 4).IsRequired();
        debt.Property(a => a.FechaLimite).HasColumnName("fecha_limite");
        debt.Property(a => a.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        debt.Property(a => a.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        debt.HasOne(a => a.Alumno)
            .WithMany()
            .HasForeignKey(a => a.Matricula)
            .OnDelete(DeleteBehavior.Cascade);

        debt.HasOne(a => a.Periodo)
            .WithMany()
            .HasForeignKey(a => a.IdPeriodo)
            .OnDelete(DeleteBehavior.Restrict);

        // 8. Fee Concepts (Conceptos de Cobro) Mapping
        var feeConcept = modelBuilder.Entity<ConceptoCobro>();
        feeConcept.ToTable("conceptos_cobro");
        feeConcept.HasKey(c => c.Id).HasName("pk_conceptos_cobro");
        feeConcept.Property(c => c.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        feeConcept.Property(c => c.Clave).HasColumnName("clave").HasMaxLength(30).IsRequired();
        feeConcept.Property(c => c.Descripcion).HasColumnName("descripcion").HasMaxLength(200).IsRequired();
        feeConcept.Property(c => c.CuotaBase).HasColumnName("cuota_base").HasPrecision(12, 4).IsRequired();
        feeConcept.Property(c => c.Orden).HasColumnName("orden");
        feeConcept.Property(c => c.CuentaReferencia).HasColumnName("cuenta_referencia").HasMaxLength(30);
        feeConcept.Property(c => c.AplicaBeca).HasColumnName("aplica_beca").IsRequired();
        feeConcept.Property(c => c.Categoria).HasColumnName("categoria").HasMaxLength(50).IsRequired();
        feeConcept.Property(c => c.IsActive).HasColumnName("is_active").IsRequired();

        // 9. Folios Mapping
        var folio = modelBuilder.Entity<Folio>();
        folio.ToTable("folios");
        folio.HasKey(f => f.NumeroFolio).HasName("pk_folios");
        folio.Property(f => f.NumeroFolio).HasColumnName("numero_folio").ValueGeneratedNever();
        folio.Property(f => f.Serie).HasColumnName("serie").HasMaxLength(10).IsRequired();
        folio.Property(f => f.FechaCreacion).HasColumnName("fecha_creacion").HasDefaultValueSql("CURRENT_TIMESTAMP");
        folio.Property(f => f.Observaciones).HasColumnName("observaciones");

        // 10. Income Policies (Polizas de Ingreso) Mapping
        var incomePolicy = modelBuilder.Entity<PolizaIngreso>();
        incomePolicy.ToTable("polizas_ingreso");
        incomePolicy.HasKey(p => p.IdPoliza).HasName("pk_polizas_ingreso");
        incomePolicy.Property(p => p.IdPoliza).HasColumnName("id_poliza").ValueGeneratedOnAdd();
        incomePolicy.Property(p => p.NumeroPoliza).HasColumnName("numero_poliza").HasMaxLength(50).IsRequired();
        incomePolicy.Property(p => p.FechaPoliza).HasColumnName("fecha_poliza").IsRequired();
        incomePolicy.Property(p => p.TotalRecaudado).HasColumnName("total_recaudado").HasPrecision(12, 4).IsRequired();
        incomePolicy.Property(p => p.CajeroUsuario).HasColumnName("cajero_usuario").HasMaxLength(64).IsRequired();
        incomePolicy.Property(p => p.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        incomePolicy.Property(p => p.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

        // 11. Cash Receipts (Recibos) Mapping
        var receipt = modelBuilder.Entity<Recibo>();
        receipt.ToTable("recibos");
        receipt.HasKey(r => r.Id).HasName("pk_recibos");
        receipt.HasIndex(r => r.NumeroRecibo).IsUnique().HasDatabaseName("uq_recibos_numero");

        receipt.Property(r => r.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        receipt.Property(r => r.NumeroRecibo).HasColumnName("numero_recibo").ValueGeneratedOnAdd();
        receipt.Property(r => r.FolioAdministrativo).HasColumnName("folio_administrativo").HasMaxLength(50).IsRequired();
        receipt.Property(r => r.FechaOperacion).HasColumnName("fecha_operacion").HasDefaultValueSql("CURRENT_TIMESTAMP");
        receipt.Property(r => r.FechaEfectivaPago).HasColumnName("fecha_efectiva_pago").HasDefaultValueSql("CURRENT_TIMESTAMP");
        receipt.Property(r => r.AlumnoMatricula).HasColumnName("alumno_matricula").HasMaxLength(20).IsRequired();
        receipt.Property(r => r.AlumnoNombre).HasColumnName("alumno_nombre").HasMaxLength(160).IsRequired();
        receipt.Property(r => r.AlumnoCarrera).HasColumnName("alumno_carrera").HasMaxLength(100).IsRequired();
        receipt.Property(r => r.AlumnoSemestre).HasColumnName("alumno_semestre").IsRequired();
        receipt.Property(r => r.AlumnoTurno).HasColumnName("alumno_turno").HasMaxLength(20).IsRequired();
        receipt.Property(r => r.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(30).IsRequired();
        receipt.Property(r => r.ReferenciaBancaria).HasColumnName("referencia_bancaria").HasMaxLength(50);
        receipt.Property(r => r.CuentaBancaria).HasColumnName("cuenta_bancaria").HasMaxLength(50);
        receipt.Property(r => r.FechaBancaria).HasColumnName("fecha_bancaria");
        receipt.Property(r => r.Subtotal).HasColumnName("subtotal").HasPrecision(12, 4).IsRequired();
        receipt.Property(r => r.DescuentoTotal).HasColumnName("descuento_total").HasPrecision(12, 4).IsRequired();
        receipt.Property(r => r.Total).HasColumnName("total").HasPrecision(12, 4).IsRequired();
        receipt.Property(r => r.Status).HasColumnName("status").HasDefaultValue((short)1);
        receipt.Property(r => r.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        receipt.Property(r => r.TipoRecibo).HasColumnName("tipo_recibo").HasMaxLength(20).HasDefaultValue("DEFINITIVO");
        receipt.Property(r => r.IsLocked).HasColumnName("is_locked").HasDefaultValue(false);
        receipt.Property(r => r.PolizaId).HasColumnName("poliza_id");
        receipt.Property(r => r.MotivoCancelacion).HasColumnName("motivo_cancelacion").HasMaxLength(500);
        receipt.Property(r => r.FechaCancelacion).HasColumnName("fecha_cancelacion");
        receipt.Property(r => r.CajeroUsuario).HasColumnName("cajero_usuario").HasMaxLength(64).IsRequired();
        receipt.Property(r => r.CajeroNombre).HasColumnName("cajero_nombre").HasMaxLength(160).IsRequired();

        receipt.HasOne(r => r.Alumno)
            .WithMany()
            .HasForeignKey(r => r.AlumnoMatricula)
            .OnDelete(DeleteBehavior.Restrict);

        receipt.HasOne(r => r.Poliza)
            .WithMany()
            .HasForeignKey(r => r.PolizaId)
            .OnDelete(DeleteBehavior.SetNull);

        receipt.HasMany(r => r.Detalles)
            .WithOne(d => d.Recibo)
            .HasForeignKey(d => d.ReciboId)
            .OnDelete(DeleteBehavior.Cascade);

        receipt.HasMany(r => r.Movimientos)
            .WithOne(m => m.Recibo)
            .HasForeignKey(m => m.ReciboId)
            .OnDelete(DeleteBehavior.Cascade);

        // 12. Receipt Line Items (Detalles de Recibo) Mapping
        var receiptDetail = modelBuilder.Entity<DetalleRecibo>();
        receiptDetail.ToTable("detalles_recibo");
        receiptDetail.HasKey(d => d.Id).HasName("pk_detalles_recibo");
        receiptDetail.Property(d => d.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        receiptDetail.Property(d => d.ReciboId).HasColumnName("recibo_id").IsRequired();
        receiptDetail.Property(d => d.ConceptoId).HasColumnName("concepto_id");
        receiptDetail.Property(d => d.Descripcion).HasColumnName("descripcion").HasMaxLength(200).IsRequired();
        receiptDetail.Property(d => d.Cantidad).HasColumnName("cantidad").IsRequired();
        receiptDetail.Property(d => d.CuotaUnitario).HasColumnName("cuota_unitario").HasPrecision(12, 4).IsRequired();
        receiptDetail.Property(d => d.DescuentoBeca).HasColumnName("descuento_beca").HasPrecision(12, 4).IsRequired();
        receiptDetail.Property(d => d.ImporteTotal).HasColumnName("importe_total").HasPrecision(12, 4).IsRequired();
        receiptDetail.Property(d => d.PeriodoAno).HasColumnName("periodo_ano").HasMaxLength(20);

        receiptDetail.HasOne(d => d.Concepto)
            .WithMany()
            .HasForeignKey(d => d.ConceptoId)
            .OnDelete(DeleteBehavior.SetNull);

        // 13. Payment Movements Mapping
        var paymentMovement = modelBuilder.Entity<MovimientoPago>();
        paymentMovement.ToTable("movimientos_pago");
        paymentMovement.HasKey(m => m.IdMovimiento).HasName("pk_movimientos_pago");
        paymentMovement.Property(m => m.IdMovimiento).HasColumnName("id_movimiento").ValueGeneratedOnAdd();
        paymentMovement.Property(m => m.ReciboId).HasColumnName("recibo_id").IsRequired();
        paymentMovement.Property(m => m.FormaPago).HasColumnName("forma_pago").HasMaxLength(30).IsRequired();
        paymentMovement.Property(m => m.ReferenciaBancaria).HasColumnName("referencia_bancaria").HasMaxLength(100);
        paymentMovement.Property(m => m.Monto).HasColumnName("monto").HasPrecision(12, 4).IsRequired();
        paymentMovement.Property(m => m.FechaMovimiento).HasColumnName("fecha_movimiento").HasDefaultValueSql("CURRENT_TIMESTAMP");
        paymentMovement.Property(m => m.CajeroUsuario).HasColumnName("cajero_usuario").HasMaxLength(64).IsRequired();
    }
}
