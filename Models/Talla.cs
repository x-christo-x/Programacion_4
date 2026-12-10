using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Talla
    {
        [Key]
        public int IdTalla { get; set; }

        [Required]
        [StringLength(10)]
        public string Nombre { get; set; } = string.Empty;
    }
}