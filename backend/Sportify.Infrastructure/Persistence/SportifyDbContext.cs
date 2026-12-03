using Microsoft.EntityFrameworkCore;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Security;

namespace Sportify.Infrastructure.Persistence;

public class SportifyDbContext : DbContext
{
    private int? _explicitTenantId;
    private int? _explicitUserId;
    private string? _explicitRole;
    private bool _explicitRlsEnabled;

    public SportifyDbContext(DbContextOptions<SportifyDbContext> options) : base(options) { }

    public int? CurrentTenantId => _explicitRlsEnabled ? _explicitTenantId : TenantRlsContext.Current?.TenantId;
    public int? CurrentUserId => _explicitRlsEnabled ? _explicitUserId : TenantRlsContext.Current?.UserId;
    public bool IsRlsActive => _explicitRlsEnabled || (TenantRlsContext.Current?.IsEnabled ?? false);
    public bool IsMemberScoped =>
        (_explicitRlsEnabled && string.Equals(_explicitRole, "MIEMBRO", StringComparison.OrdinalIgnoreCase)) ||
        (TenantRlsContext.Current?.IsMemberScoped ?? false);

    /// <summary>Activa el filtrado Row Level Security (RLS) por Sede/Tenant y/o Usuario para esta instancia.</summary>
    public void ConfigureRls(int? tenantId, int? userId = null, string? role = null)
    {
        _explicitTenantId = tenantId;
        _explicitUserId = userId;
        _explicitRole = role;
        _explicitRlsEnabled = true;
    }

    /// <summary>Restablece el estado de RLS a su configuración global por defecto.</summary>
    public void ClearRls()
    {
        _explicitTenantId = null;
        _explicitUserId = null;
        _explicitRole = null;
        _explicitRlsEnabled = false;
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<UsuarioRol> UsuarioRoles => Set<UsuarioRol>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<PlanMembresia> PlanesMembresia => Set<PlanMembresia>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<ComprobantePago> ComprobantesPago => Set<ComprobantePago>();
    public DbSet<Sede> Sedes => Set<Sede>();
    public DbSet<Entrenamiento> Entrenamientos => Set<Entrenamiento>();
    public DbSet<Asistencia> Asistencias => Set<Asistencia>();
    public DbSet<Competencia> Competencias => Set<Competencia>();
    public DbSet<InscripcionCompetencia> InscripcionesCompetencia => Set<InscripcionCompetencia>();
    public DbSet<EvaluacionCompetencia> EvaluacionesCompetencia => Set<EvaluacionCompetencia>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<FichaMedica> FichasMedicas => Set<FichaMedica>();
    public DbSet<Acudiente> Acudientes => Set<Acudiente>();
    public DbSet<LiquidacionMensual> LiquidacionesMensuales => Set<LiquidacionMensual>();
    public DbSet<MovimientoSaldoFavor> MovimientosSaldoFavor => Set<MovimientoSaldoFavor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ─── Usuario ──────────────────────────────────────────────────────────
        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(u => u.Apellido).IsRequired().HasMaxLength(100);
            entity.Property(u => u.Correo).IsRequired().HasMaxLength(256);
            entity.HasIndex(u => u.Correo).IsUnique();
            entity.Property(u => u.ContrasenaHash).IsRequired();
            entity.Property(u => u.Activo).HasDefaultValue(true);
            entity.Property(u => u.IntentosFallidos).HasDefaultValue(0);
            entity.Property(u => u.PreferenciaTema).HasMaxLength(20).HasDefaultValue("system");
            entity.Property(u => u.CarnetQrHuella).HasMaxLength(64);
            entity.Property(u => u.CreadoEn).HasDefaultValueSql("(UTC_TIMESTAMP())");
            entity.HasQueryFilter(u =>
                !IsRlsActive || CurrentTenantId == null || u.SedeId == CurrentTenantId);
        });

        // ─── Rol ──────────────────────────────────────────────────────────────
        modelBuilder.Entity<Rol>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Nombre).IsRequired().HasMaxLength(50);
            entity.HasIndex(r => r.Nombre).IsUnique();
        });

        // ─── UsuarioRol ───────────────────────────────────────────────────────
        modelBuilder.Entity<UsuarioRol>(entity =>
        {
            entity.HasKey(ur => ur.Id);
            entity.HasIndex(ur => new { ur.UsuarioId, ur.RolId }).IsUnique();

            entity.HasOne(ur => ur.Usuario)
                  .WithMany(u => u.UsuarioRoles)
                  .HasForeignKey(ur => ur.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ur => ur.Rol)
                  .WithMany(r => r.UsuarioRoles)
                  .HasForeignKey(ur => ur.RolId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ─── PlanMembresia ────────────────────────────────────────────────────
        modelBuilder.Entity<PlanMembresia>(entity =>
        {
            entity.HasKey(pl => pl.Id);
            entity.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(p => p.PrecioCOP).HasColumnType("decimal(18,2)");
        });

        // ─── Membresia ────────────────────────────────────────────────────────
        modelBuilder.Entity<Membresia>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.HasQueryFilter(m =>
                (!IsRlsActive || !IsMemberScoped || CurrentUserId == null || m.UsuarioId == CurrentUserId)
                && (!IsRlsActive || CurrentTenantId == null || m.Usuario.SedeId == CurrentTenantId));

            entity.Property(m => m.Estado)
                  .HasConversion<string>()
                  .HasMaxLength(50);

            entity.Property(m => m.PrecioPactadoCOP).HasColumnType("decimal(18,2)");
            entity.Property(m => m.AbonadoPeriodoAbiertoCOP).HasColumnType("decimal(18,2)");

            entity.HasOne(m => m.Usuario)
                  .WithMany(u => u.Membresias)
                  .HasForeignKey(m => m.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.PlanMembresia)
                  .WithMany(p => p.Membresias)
                  .HasForeignKey(m => m.PlanMembresiaId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ─── Pago ─────────────────────────────────────────────────────────────
        modelBuilder.Entity<Pago>(entity =>
        {
            entity.HasKey(pl => pl.Id);
            entity.Property(p => p.MontoCOP).HasColumnType("decimal(18,2)");
            entity.Property(p => p.TipoPago).HasConversion<string>().HasMaxLength(30).HasDefaultValue(TipoPago.MENSUALIDAD_TOTAL);
            entity.Property(p => p.DescripcionConcepto).HasMaxLength(500);
            entity.HasOne(p => p.Competencia).WithMany().HasForeignKey(p => p.CompetenciaId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(p => p.ComentarioRechazo)
                  .HasMaxLength(1000)
                  .HasConversion<NullableEncryptedStringConverter>();

            entity.Property(p => p.Estado)
                  .HasConversion<string>()
                  .HasMaxLength(50);

            // Borrado logico: solo devuelve pagos no eliminados
            entity.HasQueryFilter(p => p.EliminadoEn == null
                && (!IsRlsActive || !IsMemberScoped || CurrentUserId == null || p.UsuarioId == CurrentUserId)
                && (!IsRlsActive || CurrentTenantId == null || p.Usuario.SedeId == CurrentTenantId));

            entity.HasOne(p => p.Usuario)
                  .WithMany(u => u.Pagos)
                  .HasForeignKey(p => p.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Membresia)
                  .WithMany(m => m.Pagos)
                  .HasForeignKey(p => p.MembresiaId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Evitar ciclos de referencias multiples
            entity.HasOne(p => p.AprobadoPor)
                  .WithMany()
                  .HasForeignKey(p => p.AprobadoPorId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ─── ComprobantePago ─────────────────────────────────────────────────
        modelBuilder.Entity<ComprobantePago>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.NombreArchivo).IsRequired().HasMaxLength(500);
            entity.HasQueryFilter(c => c.Pago.EliminadoEn == null);

            // Relacion 1-1 con Pago
            entity.HasOne(c => c.Pago)
                  .WithOne(p => p.Comprobante)
                  .HasForeignKey<ComprobantePago>(c => c.PagoId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── Sede ─────────────────────────────────────────────────────────────
        modelBuilder.Entity<Sede>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(s => s.Direccion)
                  .HasMaxLength(500)
                  .HasConversion<EncryptedStringConverter>();
            entity.Property(s => s.Telefono)
                  .HasMaxLength(500)
                  .HasConversion<NullableEncryptedStringConverter>();
        });

        // ─── Entrenamiento ────────────────────────────────────────────────────
        modelBuilder.Entity<Entrenamiento>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Titulo).IsRequired().HasMaxLength(150);

            // Borrado logico
            entity.HasQueryFilter(e => e.EliminadoEn == null
                && (!IsRlsActive || CurrentTenantId == null || e.SedeId == CurrentTenantId));

            entity.HasOne(e => e.Sede)
                  .WithMany(s => s.Entrenamientos)
                  .HasForeignKey(e => e.SedeId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Evitar ciclos: Entrenador -> Usuario
            entity.HasOne(e => e.Entrenador)
                  .WithMany()
                  .HasForeignKey(e => e.EntrenadorId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ─── Asistencia ───────────────────────────────────────────────────────
        modelBuilder.Entity<Asistencia>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => new { a.UsuarioId, a.EntrenamientoId }).IsUnique();
            entity.HasQueryFilter(a => a.Entrenamiento.EliminadoEn == null
                && (!IsRlsActive || !IsMemberScoped || CurrentUserId == null || a.UsuarioId == CurrentUserId)
                && (!IsRlsActive || CurrentTenantId == null || a.Entrenamiento.SedeId == CurrentTenantId));
            entity.Property(a => a.Observaciones)
                  .HasMaxLength(1000)
                  .HasConversion<NullableEncryptedStringConverter>();

            entity.Property(a => a.Estado)
                  .HasConversion<string>()
                  .HasMaxLength(20)
                  .HasDefaultValue(EstadoAsistencia.PRESENTE);

            entity.HasOne(a => a.Usuario)
                  .WithMany(u => u.Asistencias)
                  .HasForeignKey(a => a.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Entrenamiento)
                  .WithMany(e => e.Asistencias)
                  .HasForeignKey(a => a.EntrenamientoId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── Competencia ──────────────────────────────────────────────────────
        modelBuilder.Entity<Competencia>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(200);
            
            // Borrado logico
            entity.HasQueryFilter(c => c.EliminadoEn == null);
        });

        // ─── InscripcionCompetencia ───────────────────────────────────────────
        modelBuilder.Entity<InscripcionCompetencia>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.HasIndex(i => new { i.UsuarioId, i.CompetenciaId }).IsUnique();
            entity.HasQueryFilter(i => i.Competencia != null && i.Competencia.EliminadoEn == null);

            entity.Property(i => i.Estado)
                  .HasConversion<string>()
                  .HasMaxLength(50);

            entity.HasOne(i => i.Usuario)
                  .WithMany()
                  .HasForeignKey(i => i.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Competencia)
                  .WithMany(c => c.Inscripciones)
                  .HasForeignKey(i => i.CompetenciaId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── EvaluacionCompetencia ────────────────────────────────────────────
        modelBuilder.Entity<EvaluacionCompetencia>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.HasOne(e => e.Inscripcion)
                  .WithOne(i => i.Evaluacion)
                  .HasForeignKey<EvaluacionCompetencia>(e => e.InscripcionId)
                  .OnDelete(DeleteBehavior.Cascade);

            // El mismo de la inscripción: las de una competencia eliminada se contaban en el total y no salían en la lista
            entity.HasQueryFilter(e => e.Inscripcion != null && e.Inscripcion.Competencia != null
                && e.Inscripcion.Competencia.EliminadoEn == null);

            // Evitar ciclos: EvaluadoPor -> Usuario
            entity.HasOne(e => e.EvaluadoPor)
                  .WithMany()
                  .HasForeignKey(e => e.EvaluadoPorId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ─── PasswordResetToken ───────────────────────────────────────────────
        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.CodigoHash).IsRequired().HasMaxLength(500);

        modelBuilder.Entity<AuditLog>(audit =>
        {
            audit.HasKey(a => a.Id);
            audit.Property(a => a.Rol).IsRequired().HasMaxLength(50);
            audit.Property(a => a.Accion).IsRequired().HasMaxLength(50);
            audit.Property(a => a.Entidad).IsRequired().HasMaxLength(100);
            audit.Property(a => a.MetodoHttp).IsRequired().HasMaxLength(20);
            audit.Property(a => a.Ruta).IsRequired().HasMaxLength(300);
            audit.Property(a => a.Detalle).HasMaxLength(1000);
            audit.HasIndex(a => a.FechaHoraColombia);
            audit.HasIndex(a => a.Rol);
        });

        modelBuilder.Entity<FichaMedica>(fm =>
        {
            fm.HasKey(f => f.Id);
            fm.HasIndex(f => f.UsuarioId).IsUnique();
            fm.Property(f => f.Apellidos).IsRequired().HasMaxLength(100);
            fm.Property(f => f.TipoDocumento).IsRequired().HasMaxLength(10);
            fm.Property(f => f.Identificacion).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            fm.Property(f => f.TipoSangre).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            fm.Property(f => f.Eps).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            fm.Property(f => f.PolizaSeguro).HasMaxLength(500).HasConversion<NullableEncryptedStringConverter>();
            fm.HasOne(f => f.Usuario)
              .WithMany()
              .HasForeignKey(f => f.UsuarioId)
              .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Acudiente>(ac =>
        {
            ac.HasKey(a => a.Id);
            ac.Property(a => a.Nombres).IsRequired().HasMaxLength(100);
            ac.Property(a => a.Apellidos).IsRequired().HasMaxLength(100);
            ac.Property(a => a.TipoDocumento).IsRequired().HasMaxLength(10);
            ac.Property(a => a.Telefono).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            ac.Property(a => a.Identificacion).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            ac.Property(a => a.TipoSangre).IsRequired().HasMaxLength(500).HasConversion<EncryptedStringConverter>();
            ac.HasOne(a => a.FichaMedica)
              .WithMany(f => f.Acudientes)
              .HasForeignKey(a => a.FichaMedicaId)
              .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── MovimientoSaldoFavor ────────────────────────────────────────────
        modelBuilder.Entity<MovimientoSaldoFavor>(ms =>
        {
            ms.HasKey(s => s.Id);
            ms.HasIndex(s => s.UsuarioId);
            ms.Ignore(s => s.MontoConSigno);
            ms.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
            ms.Property(s => s.MontoCOP).HasColumnType("decimal(18,2)");
            ms.Property(s => s.Detalle).IsRequired().HasMaxLength(300);

            // El deportista solo ve el suyo, igual que sus pagos
            ms.HasQueryFilter(s => (!IsRlsActive || !IsMemberScoped || CurrentUserId == null || s.UsuarioId == CurrentUserId)
                && (!IsRlsActive || CurrentTenantId == null || s.Usuario.SedeId == CurrentTenantId));

            ms.HasOne(s => s.Usuario).WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            ms.HasOne(s => s.Membresia).WithMany().HasForeignKey(s => s.MembresiaId).OnDelete(DeleteBehavior.SetNull);
            ms.HasOne(s => s.Pago).WithMany().HasForeignKey(s => s.PagoId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LiquidacionMensual>(lm =>
        {
            lm.HasKey(l => l.Id);
            lm.HasIndex(l => new { l.UsuarioId, l.Anio, l.Mes }).IsUnique();
            lm.Property(l => l.PrecioBasePlanCOP).HasColumnType("decimal(18,2)");
            lm.Property(l => l.MontoLiquidadoCOP).HasColumnType("decimal(18,2)");
            lm.Property(l => l.TipoLiquidacion).IsRequired().HasMaxLength(30);
            lm.Property(l => l.Observacion).HasMaxLength(500);
            lm.HasOne(l => l.Usuario)
              .WithMany()
              .HasForeignKey(l => l.UsuarioId)
              .OnDelete(DeleteBehavior.Cascade);
        });

            entity.HasOne(t => t.Usuario)
                  .WithMany(u => u.PasswordResetTokens)
                  .HasForeignKey(t => t.UsuarioId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── Seed Data ────────────────────────────────────────────────────────
        SeedData(modelBuilder);
    }

    private static void SeedData(ModelBuilder modelBuilder)
    {
        // Roles
        modelBuilder.Entity<Rol>().HasData(
            new Rol { Id = 1, Nombre = "ADMIN" },
            new Rol { Id = 2, Nombre = "CONTADOR" },
            new Rol { Id = 3, Nombre = "ENTRENADOR" },
            new Rol { Id = 4, Nombre = "MIEMBRO" }
        );

        // Hash for "Admin123!"
        var passwordHash = "$2a$11$mZJ.s.JDmtQaNuZhGamf6eDqrjO6KBWxUZLPUiR974ubJoxpFunHO"; 

        modelBuilder.Entity<Usuario>().HasData(
            new Usuario
            {
                Id = 1,
                Nombre = "Admin",
                Apellido = "Sportify",
                Correo = "admin@sportify.com",
                ContrasenaHash = passwordHash,
                Activo = true,
                CreadoEn = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Usuario
            {
                Id = 2,
                Nombre = "Carlos",
                Apellido = "Contador",
                Correo = "contador@sportify.com",
                ContrasenaHash = passwordHash,
                Activo = true,
                CreadoEn = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Usuario
            {
                Id = 3,
                Nombre = "Eduardo",
                Apellido = "Entrenador",
                Correo = "entrenador@sportify.com",
                ContrasenaHash = passwordHash,
                Activo = true,
                CreadoEn = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Usuario
            {
                Id = 4,
                Nombre = "Mario",
                Apellido = "Miembro",
                Correo = "miembro@sportify.com",
                ContrasenaHash = passwordHash,
                Activo = true,
                CreadoEn = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );

        // Asignar roles
        modelBuilder.Entity<UsuarioRol>().HasData(
            new UsuarioRol { Id = 1, UsuarioId = 1, RolId = 1 }, // Admin
            new UsuarioRol { Id = 2, UsuarioId = 2, RolId = 2 }, // Contador
            new UsuarioRol { Id = 3, UsuarioId = 3, RolId = 3 }, // Entrenador
            new UsuarioRol { Id = 4, UsuarioId = 4, RolId = 4 }  // Miembro
        );

        // Sedes
        modelBuilder.Entity<Sede>().HasData(
            new Sede { Id = 1, Nombre = "ESCUELA", Direccion = "Sede Formativa Escuela", Ciudad = "Bogotá" },
            new Sede { Id = 2, Nombre = "CLUB", Direccion = "Sede Competitiva Club", Ciudad = "Bogotá" }
        );

        // Planes de Membresía
        modelBuilder.Entity<PlanMembresia>().HasData(
            new PlanMembresia { Id = 1, Nombre = "Plan Básico", PrecioCOP = 50000m, DuracionDias = 30, Descripcion = "Acceso a instalaciones básicas" },
            new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120000m, DuracionDias = 30, Descripcion = "Acceso total y entrenamientos guiados" }
        );

        // Membresías
        modelBuilder.Entity<Membresia>().HasData(
            new Membresia 
            { 
                Id = 1, 
                UsuarioId = 4, // Mario (Miembro)
                PlanMembresiaId = 2, 
                FechaInicio = DateTime.UtcNow.AddDays(-40), // El pago de ejemplo cubre el primer periodo
                FechaFin = DateTime.UtcNow.AddDays(20), 
                Estado = EstadoMembresia.ACTIVA 
            }
        );

        // Pagos
        modelBuilder.Entity<Pago>().HasData(
            new Pago 
            { 
                Id = 1, 
                UsuarioId = 4, 
                MembresiaId = 1, 
                MontoCOP = 120000m, 
                FechaPago = DateTime.UtcNow.AddDays(-10), 
                Estado = EstadoPago.APROBADO, 
                AprobadoPorId = 2 // Carlos (Contador)
            }
        );

        // Competencias
        modelBuilder.Entity<Competencia>().HasData(
            new Competencia 
            { 
                Id = 1, 
                Nombre = "Torneo Relámpago", 
                Descripcion = "Torneo de fin de mes", 
                FechaInicio = DateTime.UtcNow.AddDays(5), 
                FechaFin = DateTime.UtcNow.AddDays(6), 
                Ubicacion = "Sede Principal Norte", 
                CreadoEn = DateTime.UtcNow 
            }
        );

        // Entrenamientos
        modelBuilder.Entity<Entrenamiento>().HasData(
            new Entrenamiento 
            { 
                Id = 1, 
                SedeId = 1, 
                EntrenadorId = 3, // Eduardo
                Titulo = "Entrenamiento Funcional", 
                Descripcion = "Cardio y resistencia", 
                FechaHora = DateTime.UtcNow.AddDays(1), 
                CapacidadMaxima = 20, 
                CreadoEn = DateTime.UtcNow 
            }
        );

        // Inscripciones
        modelBuilder.Entity<InscripcionCompetencia>().HasData(
            new InscripcionCompetencia 
            { 
                Id = 1, 
                UsuarioId = 4, 
                CompetenciaId = 1, 
                Estado = EstadoInscripcion.CONFIRMADA, 
                FechaInscripcion = DateTime.UtcNow 
            }
        );
    }
}
