using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TiendaVestidos.Models
{
    public class Pago
    {
        [Key]
        public int IdPago { get; set; }

        public int IdAlquiler { get; set; }

        [ForeignKey("IdAlquiler")]
        public virtual Alquiler? Alquiler { get; set; }

        public DateTime FechaPago { get; set; } = DateTime.Now;

        public decimal Monto { get; set; }

        [StringLength(20)]
        public string MetodoPago { get; set; } = "EFECTIVO";

        [StringLength(30)]
        public string Concepto { get; set; } = "ALQUILER";

        [StringLength(100)]
        public string? Referencia { get; set; }
    }
}