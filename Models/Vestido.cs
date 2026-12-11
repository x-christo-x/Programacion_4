using System;
using System.ComponentModel.DataAnnotations;

namespace TiendaVestidos.Models
{
    public class Vestido
    {
        [Key]
        public int IdVestido { get; set; }

        [Required]
        [StringLength(15)]
        public string Codigo { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Descripcion { get; set; }

        public decimal PrecioCompra { get; set; }

        public decimal PrecioAlquiler { get; set; }

        public decimal Garantia { get; set; } = 0;

        public DateOnly FechaAdquisicion { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        [StringLength(20)]
        public string Estado { get; set; } = "OPERATIVO";

        public int IdCategoria { get; set; }
        public int IdTalla { get; set; }
        public int IdColor { get; set; }

        // Nombre del objeto/archivo dentro del bucket de Supabase Storage ("vestidos"), nunca una URL completa
        [StringLength(255)]
        [Display(Name = "Archivo en Storage")]
        public string? FotoStorage { get; set; }

        public virtual Categoria? Categoria { get; set; }
        public virtual Talla? Talla { get; set; }
        public virtual Color? Color { get; set; }
    }
}
