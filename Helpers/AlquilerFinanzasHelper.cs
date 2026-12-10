using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Models;

namespace TiendaVestidos.Helpers
{
    public class ResumenFinancieroAlquiler
    {
        public int IdAlquiler { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string EstadoAlquiler { get; set; } = string.Empty;
        public decimal TotalAlquiler { get; set; }
        public decimal TotalGarantia { get; set; }
        public decimal TotalMultas { get; set; }
        public decimal TotalACobrar => TotalAlquiler + TotalGarantia + TotalMultas;
        public decimal TotalPagado { get; set; }
        public decimal TotalGarantiaDevuelta { get; set; }
        public decimal SaldoPendiente => Math.Max(0, TotalACobrar - TotalPagado);
        public decimal GarantiaDisponibleParaDevolver =>
            Math.Max(0, Math.Min(TotalGarantia, TotalPagado) - TotalMultas - TotalGarantiaDevuelta);
    }

    public static class AlquilerFinanzasHelper
    {
        public static async Task<ResumenFinancieroAlquiler?> CalcularResumenAsync(
            TiendaVestidosContext context,
            int idAlquiler,
            int? excluirIdPago = null)
        {
            var alquiler = await context.Alquiler
                .Include(a => a.Cliente)
                .FirstOrDefaultAsync(a => a.IdAlquiler == idAlquiler);

            if (alquiler == null)
            {
                return null;
            }

            var detallesActivos = await context.DetalleAlquiler
                .Where(d => d.IdAlquiler == idAlquiler && d.Estado != "CANCELADO")
                .ToListAsync();

            var detalleIds = await context.DetalleAlquiler
                .Where(d => d.IdAlquiler == idAlquiler)
                .Select(d => d.IdDetalle)
                .ToListAsync();

            var totalMultas = await context.Devolucion
                .Where(dev => detalleIds.Contains(dev.IdDetalle))
                .SumAsync(dev => (decimal?)dev.TotalMulta) ?? 0m;

            var pagosQuery = context.Pago.Where(p => p.IdAlquiler == idAlquiler);
            if (excluirIdPago.HasValue)
            {
                pagosQuery = pagosQuery.Where(p => p.IdPago != excluirIdPago.Value);
            }

            var pagos = await pagosQuery.ToListAsync();

            var totalPagado = pagos
                .Where(p => p.Concepto != "DEVOLUCION_GARANTIA")
                .Sum(p => p.Monto);

            var totalGarantiaDevuelta = pagos
                .Where(p => p.Concepto == "DEVOLUCION_GARANTIA")
                .Sum(p => p.Monto);

            return new ResumenFinancieroAlquiler
            {
                IdAlquiler = alquiler.IdAlquiler,
                ClienteNombre = alquiler.Cliente != null
                    ? $"{alquiler.Cliente.Nombres} {alquiler.Cliente.Apellidos}"
                    : "Sin cliente",
                EstadoAlquiler = alquiler.Estado,
                TotalAlquiler = detallesActivos.Sum(d => d.Subtotal),
                TotalGarantia = detallesActivos.Sum(d => d.Garantia),
                TotalMultas = totalMultas,
                TotalPagado = totalPagado,
                TotalGarantiaDevuelta = totalGarantiaDevuelta
            };
        }
    }
}
