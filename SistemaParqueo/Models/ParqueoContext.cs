using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace SistemaParqueo.Models;

public partial class ParqueoContext : DbContext
{
    public ParqueoContext() { }
    
    public ParqueoContext(DbContextOptions<ParqueoContext> options) : base(options) { }

    public virtual DbSet<PrqAutomovile> PrqAutomoviles { get; set; } = null!;
    public virtual DbSet<PrqIngresoautomovile> PrqIngresoautomoviles { get; set; } = null!;
    public virtual DbSet<PrqParqueo> PrqParqueos { get; set; } = null!;
    public virtual DbSet<PrqRole> PrqRoles { get; set; } = null!;
    public virtual DbSet<PrqUsuario> PrqUsuarios { get; set; } = null!;
    public virtual DbSet<PrqUsuarioRole> PrqUsuariosRoles { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseNpgsql("Name=ConnectionStrings:MySecretPostgresConnection");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PrqAutomovile>(entity =>
        {
            entity.ToTable("prq_automoviles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Color).HasColumnName("color");
            entity.Property(e => e.Ano).HasColumnName("ano");
            entity.Property(e => e.Fabricante).HasColumnName("fabricante");
            entity.Property(e => e.Tipo).HasColumnName("tipo");
        });

        modelBuilder.Entity<PrqParqueo>(entity =>
        {
            entity.ToTable("prq_parqueo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.NombreProvincia).HasColumnName("nombre_provincia");
            entity.Property(e => e.Nombre).HasColumnName("nombre");
            entity.Property(e => e.PrecioPorHora).HasColumnName("precio_por_hora");
        });

        modelBuilder.Entity<PrqIngresoautomovile>(entity =>
        {
            entity.ToTable("prq_ingresoautomoviles");
            entity.HasKey(e => e.Consecutivo);
            entity.Property(e => e.Consecutivo).HasColumnName("consecutivo");
            entity.Property(e => e.IdParqueo).HasColumnName("id_parqueo");
            entity.Property(e => e.IdAutomovil).HasColumnName("id_automovil");
            entity.Property(e => e.FechaHoraEntrada).HasColumnName("fecha_hora_entrada");
            entity.Property(e => e.FechaHoraSalida).HasColumnName("fecha_hora_salida");

            entity.HasOne(d => d.IdAutomovilNavigation)
                .WithMany(p => p.PrqIngresoautomoviles)
                .HasForeignKey(d => d.IdAutomovil)
                .HasConstraintName("fk_automovil");

            entity.HasOne(d => d.IdParqueoNavigation)
                .WithMany(p => p.PrqIngresoautomoviles)
                .HasForeignKey(d => d.IdParqueo)
                .HasConstraintName("fk_parqueo");
        });

        modelBuilder.Entity<PrqRole>(entity =>
        {
            entity.ToTable("prq_roles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.Nombre).HasColumnName("nombre").IsRequired();
            entity.Property(e => e.Descripcion).HasColumnName("descripcion").IsRequired();
            entity.HasIndex(e => e.Nombre).IsUnique();
            entity.HasData(
                new PrqRole { Id = 1, Nombre = "Read-only", Descripcion = "Acceso de solo lectura." },
                new PrqRole { Id = 2, Nombre = "Cajero", Descripcion = "Gestiona las operaciones de caja." },
                new PrqRole { Id = 3, Nombre = "Administrador", Descripcion = "Administra el sistema." });
        });

        modelBuilder.Entity<PrqUsuario>(entity =>
        {
            entity.ToTable("prq_usuarios");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.Nombre).HasColumnName("nombre").IsRequired();
            entity.Property(e => e.Correo).HasColumnName("correo").IsRequired();
            entity.Property(e => e.ProveedorOAuth).HasColumnName("proveedor_oauth").IsRequired();
            entity.Property(e => e.IdExterno).HasColumnName("id_externo").IsRequired();
            entity.Property(e => e.Activo).HasColumnName("activo").IsRequired();
            entity.HasIndex(e => e.Correo).IsUnique();
            entity.HasIndex(e => new { e.ProveedorOAuth, e.IdExterno }).IsUnique();
        });

        modelBuilder.Entity<PrqUsuarioRole>(entity =>
        {
            entity.ToTable("prq_usuarios_roles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario").IsRequired();
            entity.Property(e => e.IdRole).HasColumnName("id_role").IsRequired();
            entity.HasIndex(e => new { e.IdUsuario, e.IdRole }).IsUnique();
            entity.HasOne(e => e.IdUsuarioNavigation)
                .WithMany(e => e.PrqUsuariosRoles)
                .HasForeignKey(e => e.IdUsuario)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.IdRoleNavigation)
                .WithMany(e => e.PrqUsuariosRoles)
                .HasForeignKey(e => e.IdRole)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}