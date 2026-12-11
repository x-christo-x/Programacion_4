using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TiendaVestidos.Models
{
    public class Alquiler
    {
        [Key]
        [Column("id_alquiler")]
        public int IdAlquiler { get; set; }

        [StringLength(25)]
        [Column("codigo")]
        [Display(Name = "Código / Ticket")]
        public string Codigo { get; set; } = string.Empty;

        [Required]
        [Column("id_cliente")]
        public int IdCliente { get; set; }

        [Required]
        [Column("id_empleado")]
        public int IdEmpleado { get; set; }

        [Column("fecha_registro")]
        public DateTime FechaRegistro { get; set; } = DateTime.Now;

        [Required]
        [StringLength(20)]
        [Column("estado")]
        public string Estado { get; set; } = "RESERVADO";

        [Column("observaciones")]
        public string? Observaciones { get; set; }

        // Navigation properties
        [ForeignKey("IdCliente")]
        public virtual Cliente? Cliente { get; set; }

        [ForeignKey("IdEmpleado")]
        public virtual Empleado? Empleado { get; set; }
    }
}
