using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class DetalleAlquiler
    {
        [Key]
        public int IdDetalle { get; set; }

        public int IdAlquiler { get; set; }
        public int IdVestido { get; set; }

        public DateOnly FechaInicio { get; set; }
        public DateOnly FechaFin { get; set; }

        public decimal PrecioAlquiler { get; set; }

        public decimal Descuento { get; set; } = 0;

        public decimal Garantia { get; set; } = 0;

        public string Estado { get; set; } = "RESERVADO";

        // Computed property (database-generated)
        public decimal Subtotal { get; set; }

        public virtual Alquiler? Alquiler { get; set; }
        public virtual Vestido? Vestido { get; set; }
    }
}