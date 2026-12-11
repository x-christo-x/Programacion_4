using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Models;

namespace TiendaVestidos.Models
{
    public class TiendaVestidosContext : DbContext
    {
        public TiendaVestidosContext(DbContextOptions<TiendaVestidosContext> options)
            : base(options)
        {
        }

        public DbSet<Cliente> Cliente { get; set; }
        public DbSet<Empleado> Empleado { get; set; }
        public DbSet<Categoria> Categoria { get; set; }
        public DbSet<Talla> Talla { get; set; }
        public DbSet<Color> Color { get; set; }
        public DbSet<Vestido> Vestido { get; set; }
        public DbSet<Alquiler> Alquiler { get; set; }
        public DbSet<DetalleAlquiler> DetalleAlquiler { get; set; }
        public DbSet<Pago> Pago { get; set; }
        public DbSet<Devolucion> Devolucion { get; set; }
        public DbSet<Mantenimiento> Mantenimiento { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configuración de Cliente
            modelBuilder.Entity<Cliente>(entity =>
            {
                entity.ToTable("cliente");
                entity.HasKey(e => e.IdCliente);
                entity.Property(e => e.IdCliente).HasColumnName("id_cliente").ValueGeneratedOnAdd();
                entity.Property(e => e.Ci).HasColumnName("ci").HasMaxLength(15).IsRequired().IsUnicode(false);
                entity.Property(e => e.Nombres).HasColumnName("nombres").HasMaxLength(80).IsRequired();
                entity.Property(e => e.Apellidos).HasColumnName("apellidos").HasMaxLength(80).IsRequired();
                entity.Property(e => e.Telefono).HasColumnName("telefono").HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.Correo).HasColumnName("correo").HasMaxLength(100).IsUnicode(false);
                entity.Property(e => e.Direccion).HasColumnName("direccion").HasMaxLength(150).IsUnicode(false);
                entity.Property(e => e.FechaRegistro).HasColumnName("fecha_registro").HasDefaultValueSql("CURRENT_DATE");
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);
            });

            // Configuración de Empleado
            modelBuilder.Entity<Empleado>(entity =>
            {
                entity.ToTable("empleado");
                entity.HasKey(e => e.IdEmpleado);
                entity.Property(e => e.IdEmpleado).HasColumnName("id_empleado").ValueGeneratedOnAdd();
                entity.Property(e => e.Ci).HasColumnName("ci").HasMaxLength(15).IsRequired().IsUnicode(false);
                entity.Property(e => e.Nombres).HasColumnName("nombres").HasMaxLength(80).IsRequired();
                entity.Property(e => e.Apellidos).HasColumnName("apellidos").HasMaxLength(80).IsRequired();
                entity.Property(e => e.Cargo).HasColumnName("cargo").HasMaxLength(50).IsUnicode(false);
                entity.Property(e => e.Telefono).HasColumnName("telefono").HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.Salario).HasColumnName("salario").HasColumnType("numeric(10,2)");
                entity.Property(e => e.Activo).HasColumnName("activo").HasDefaultValue(true);
            });

            // Configuración de Categoria
            modelBuilder.Entity<Categoria>(entity =>
            {
                entity.ToTable("categoria");
                entity.HasKey(e => e.IdCategoria);
                entity.Property(e => e.IdCategoria).HasColumnName("id_categoria").ValueGeneratedOnAdd();
                entity.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(50).IsRequired().IsUnicode(false);
                entity.Property(e => e.Descripcion).HasColumnName("descripcion").HasMaxLength(200).IsUnicode(false);
            });

            // Configuración de Talla
            modelBuilder.Entity<Talla>(entity =>
            {
                entity.ToTable("talla");
                entity.HasKey(e => e.IdTalla);
                entity.Property(e => e.IdTalla).HasColumnName("id_talla").ValueGeneratedOnAdd();
                entity.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(10).IsRequired().IsUnicode(false);
            });

            // Configuración de Color
            modelBuilder.Entity<Color>(entity =>
            {
                entity.ToTable("color");
                entity.HasKey(e => e.IdColor);
                entity.Property(e => e.IdColor).HasColumnName("id_color").ValueGeneratedOnAdd();
                entity.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(40).IsRequired().IsUnicode(false);
            });

            // Configuración de Vestido
            modelBuilder.Entity<Vestido>(entity =>
            {
                entity.ToTable("vestido");
                entity.HasKey(e => e.IdVestido);
                entity.Property(e => e.IdVestido).HasColumnName("id_vestido").ValueGeneratedOnAdd();
                entity.Property(e => e.Codigo).HasColumnName("codigo").HasMaxLength(15).IsRequired().IsUnicode(false);
                entity.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(100).IsRequired();
                entity.Property(e => e.Descripcion).HasColumnName("descripcion").IsRequired(false);
                entity.Property(e => e.PrecioCompra).HasColumnName("precio_compra").HasColumnType("numeric(10,2)");
                entity.Property(e => e.PrecioAlquiler).HasColumnName("precio_alquiler").HasColumnType("numeric(10,2)");
                entity.Property(e => e.Garantia).HasColumnName("garantia").HasColumnType("numeric(10,2)");
                entity.Property(e => e.FechaAdquisicion).HasColumnName("fecha_adquisicion").HasDefaultValueSql("CURRENT_DATE");
                entity.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
                entity.Property(e => e.IdCategoria).HasColumnName("id_categoria");
                entity.Property(e => e.IdTalla).HasColumnName("id_talla");
                entity.Property(e => e.IdColor).HasColumnName("id_color");
                entity.Property(e => e.FotoStorage).HasColumnName("foto_storage").HasMaxLength(255).IsRequired(false);

                // Foreign keys
                entity.HasOne(e => e.Categoria).WithMany().HasForeignKey(e => e.IdCategoria).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Talla).WithMany().HasForeignKey(e => e.IdTalla).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Color).WithMany().HasForeignKey(e => e.IdColor).OnDelete(DeleteBehavior.Restrict);
            });

            // Configuración de Alquiler
            modelBuilder.Entity<Alquiler>(entity =>
            {
                entity.ToTable("alquiler");
                entity.HasKey(e => e.IdAlquiler);
                entity.Property(e => e.IdAlquiler).HasColumnName("id_alquiler").ValueGeneratedOnAdd();
                entity.Property(e => e.Codigo).HasColumnName("codigo").HasMaxLength(25).IsRequired().IsUnicode(false);
                entity.HasIndex(e => e.Codigo).IsUnique();
                entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
                entity.Property(e => e.IdEmpleado).HasColumnName("id_empleado");
                entity.Property(e => e.FechaRegistro).HasColumnName("fecha_registro").HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired().HasDefaultValue("RESERVADO");
                entity.Property(e => e.Observaciones).HasColumnName("observaciones").IsRequired(false);

                // Foreign keys
                entity.HasOne(e => e.Cliente).WithMany().HasForeignKey(e => e.IdCliente).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Empleado).WithMany().HasForeignKey(e => e.IdEmpleado).OnDelete(DeleteBehavior.Restrict);
            });

            // Configuración de DetalleAlquiler
            modelBuilder.Entity<DetalleAlquiler>(entity =>
            {
                entity.ToTable("detalle_alquiler");
                entity.HasKey(e => e.IdDetalle);
                entity.Property(e => e.IdDetalle).HasColumnName("id_detalle").ValueGeneratedOnAdd();
                entity.Property(e => e.IdAlquiler).HasColumnName("id_alquiler");
                entity.Property(e => e.IdVestido).HasColumnName("id_vestido");
                entity.Property(e => e.FechaInicio).HasColumnName("fecha_inicio").IsRequired();
                entity.Property(e => e.FechaFin).HasColumnName("fecha_fin").IsRequired();
                entity.Property(e => e.PrecioAlquiler).HasColumnName("precio_alquiler").HasColumnType("numeric(10,2)");
                entity.Property(e => e.Descuento).HasColumnName("descuento").HasColumnType("numeric(10,2)").HasDefaultValue(0);
                entity.Property(e => e.Garantia).HasColumnName("garantia").HasColumnType("numeric(10,2)").HasDefaultValue(0);
                entity.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(20).HasDefaultValue("RESERVADO");

                // Generated property subtotal
                entity.Property(e => e.Subtotal).HasColumnName("subtotal").HasColumnType("numeric(10,2)")
                    .ValueGeneratedOnAddOrUpdate()
                    .HasComputedColumnSql("(precio_alquiler - descuento)", stored: true);

                // Foreign keys
                entity.HasOne(e => e.Alquiler).WithMany().HasForeignKey(e => e.IdAlquiler).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Vestido).WithMany().HasForeignKey(e => e.IdVestido).OnDelete(DeleteBehavior.Restrict);
            });

            // Configuración de Pago
            modelBuilder.Entity<Pago>(entity =>
            {
                entity.ToTable("pago");
                entity.HasKey(e => e.IdPago);
                entity.Property(e => e.IdPago).HasColumnName("id_pago").ValueGeneratedOnAdd();
                entity.Property(e => e.IdAlquiler).HasColumnName("id_alquiler");
                entity.Property(e => e.FechaPago).HasColumnName("fecha_pago").HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(e => e.Monto).HasColumnName("monto").HasColumnType("numeric(10,2)");
                entity.Property(e => e.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(20).IsRequired().HasDefaultValue("EFECTIVO");
                entity.Property(e => e.Concepto).HasColumnName("concepto").HasMaxLength(30).IsRequired().HasDefaultValue("ALQUILER");
                entity.Property(e => e.Referencia).HasColumnName("referencia").HasMaxLength(100).IsUnicode(false);

                // Foreign key
                entity.HasOne(e => e.Alquiler).WithMany().HasForeignKey(e => e.IdAlquiler).OnDelete(DeleteBehavior.Restrict);
            });

            // Configuración de Devolucion
            modelBuilder.Entity<Devolucion>(entity =>
            {
                entity.ToTable("devolucion");
                entity.HasKey(e => e.IdDevolucion);
                entity.Property(e => e.IdDevolucion).HasColumnName("id_devolucion").ValueGeneratedOnAdd();
                entity.Property(e => e.IdDetalle).HasColumnName("id_detalle").IsRequired();
                entity.Property(e => e.FechaDevolucion).HasColumnName("fecha_devolucion").HasDefaultValueSql("CURRENT_DATE");
                entity.Property(e => e.EstadoVestido).HasColumnName("estado_vestido").HasMaxLength(20).IsRequired().HasDefaultValue("BUENO");
                entity.Property(e => e.MultaRetraso).HasColumnName("multa_retraso").HasColumnType("numeric(10,2)").HasDefaultValue(0);
                entity.Property(e => e.MultaDanio).HasColumnName("multa_danio").HasColumnType("numeric(10,2)").HasDefaultValue(0);
                entity.Property(e => e.Observaciones).HasColumnName("observaciones").IsRequired(false);

                // Generated property total_multa
                entity.Property(e => e.TotalMulta).HasColumnName("total_multa").HasColumnType("numeric(10,2)")
                    .ValueGeneratedOnAddOrUpdate()
                    .HasComputedColumnSql("(multa_retraso + multa_danio)", stored: true);

                // Foreign key
                entity.HasOne(e => e.Detalle).WithOne().HasForeignKey<Devolucion>(e => e.IdDetalle).OnDelete(DeleteBehavior.Restrict);
            });

            // Configuración de Mantenimiento
            modelBuilder.Entity<Mantenimiento>(entity =>
            {
                entity.ToTable("mantenimiento");
                entity.HasKey(e => e.IdMantenimiento);
                entity.Property(e => e.IdMantenimiento).HasColumnName("id_mantenimiento").ValueGeneratedOnAdd();
                entity.Property(e => e.IdVestido).HasColumnName("id_vestido");
                entity.Property(e => e.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired().HasDefaultValue("LAVADO");
                entity.Property(e => e.FechaInicio).HasColumnName("fecha_inicio").HasDefaultValueSql("CURRENT_DATE").IsRequired();
                entity.Property(e => e.FechaFin).HasColumnName("fecha_fin");
                entity.Property(e => e.Costo).HasColumnName("costo").HasColumnType("numeric(10,2)").HasDefaultValue(0);
                entity.Property(e => e.Descripcion).HasColumnName("descripcion").IsRequired(false);
                entity.Property(e => e.Estado).HasColumnName("estado").HasMaxLength(20).HasDefaultValue("PENDIENTE");

                // Foreign key
                entity.HasOne(e => e.Vestido).WithMany().HasForeignKey(e => e.IdVestido).OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}