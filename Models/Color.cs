using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Color
    {
        [Key]
        public int IdColor { get; set; }

        [Required]
        [StringLength(40)]
        public string Nombre { get; set; } = string.Empty;
    }
}