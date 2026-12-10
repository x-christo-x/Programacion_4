using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Cliente
    {
        [Key]
        public int IdCliente { get; set; }

        [Required]
        [StringLength(15)]
        public string Ci { get; set; } = string.Empty;

        [Required]
        [StringLength(80)]
        public string Nombres { get; set; } = string.Empty;

        [Required]
        [StringLength(80)]
        public string Apellidos { get; set; } = string.Empty;

        [StringLength(20)]
        public string? Telefono { get; set; }

        [StringLength(100)]
        public string? Correo { get; set; }

        [StringLength(150)]
        public string? Direccion { get; set; }

        public DateOnly FechaRegistro { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        public bool Activo { get; set; } = true;
    }
}