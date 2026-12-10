using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Empleado
    {
        [Key]
        public int IdEmpleado { get; set; }

        [Required]
        [StringLength(15)]
        public string Ci { get; set; } = string.Empty;

        [Required]
        [StringLength(80)]
        public string Nombres { get; set; } = string.Empty;

        [Required]
        [StringLength(80)]
        public string Apellidos { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Cargo { get; set; }

        [StringLength(20)]
        public string? Telefono { get; set; }

        public decimal Salario { get; set; }

        public bool Activo { get; set; } = true;
    }
}