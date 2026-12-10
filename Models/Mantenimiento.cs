using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Mantenimiento
    {
        [Key]
        public int IdMantenimiento { get; set; }

        public int IdVestido { get; set; }

        [StringLength(20)]
        public string Tipo { get; set; } = "LAVADO";

        public DateOnly FechaInicio { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public DateOnly? FechaFin { get; set; }

        public decimal Costo { get; set; } = 0;

        [StringLength(500)]
        public string? Descripcion { get; set; }

        [StringLength(20)]
        public string Estado { get; set; } = "PENDIENTE";

        public virtual Vestido? Vestido { get; set; }
    }
}