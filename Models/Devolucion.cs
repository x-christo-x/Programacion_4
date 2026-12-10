using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Devolucion
    {
        [Key]
        public int IdDevolucion { get; set; }

        public int IdDetalle { get; set; }

        public DateOnly FechaDevolucion { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        [StringLength(20)]
        public string EstadoVestido { get; set; } = "BUENO";

        public decimal MultaRetraso { get; set; } = 0;

        public decimal MultaDanio { get; set; } = 0;

        [StringLength(500)]
        public string? Observaciones { get; set; }

        // Computed property (database-generated)
        public decimal TotalMulta { get; set; }

        public virtual DetalleAlquiler? Detalle { get; set; }
    }
}