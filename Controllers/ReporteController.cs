using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Controllers
{
    public class ReporteController : Controller
    {
        private readonly TiendaVestidosContext _context;
        private readonly IVestidoStorageService _storage;

        public ReporteController(TiendaVestidosContext context, IVestidoStorageService storage)
        {
            _context = context;
            _storage = storage;
        }

        private (DateOnly Desde, DateOnly Hasta) NormalizarRango(DateOnly? fechaDesde, DateOnly? fechaHasta)
        {
            var hoy = DateOnly.FromDateTime(DateTime.Now);
            var desde = fechaDesde ?? new DateOnly(hoy.Year, hoy.Month, 1);
            var hasta = fechaHasta ?? hoy;

            if (hasta < desde)
            {
                (desde, hasta) = (hasta, desde);
            }

            return (desde, hasta);
        }

        public async Task<IActionResult> Index(DateOnly? fechaDesde, DateOnly? fechaHasta)
        {
            var (desde, hasta) = NormalizarRango(fechaDesde, fechaHasta);
            var desdeDt = desde.ToDateTime(TimeOnly.MinValue);
            var hastaDt = hasta.ToDateTime(TimeOnly.MaxValue);

            var alquileres = await _context.Alquiler
                .Include(a => a.Cliente)
                .Include(a => a.Empleado)
                .Where(a => a.FechaRegistro >= desdeDt && a.FechaRegistro <= hastaDt)
                .OrderByDescending(a => a.FechaRegistro)
                .ToListAsync();

            var detalles = await _context.DetalleAlquiler
                .Include(d => d.Vestido)
                .Where(d => d.FechaInicio >= desde && d.FechaInicio <= hasta && d.Estado != "CANCELADO")
                .ToListAsync();

            var pagos = await _context.Pago
                .Include(p => p.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Where(p => p.FechaPago >= desdeDt && p.FechaPago <= hastaDt)
                .OrderByDescending(p => p.FechaPago)
                .ToListAsync();

            var devoluciones = await _context.Devolucion
                .Include(dev => dev.Detalle)
                .ThenInclude(det => det!.Vestido)
                .Include(dev => dev.Detalle)
                .ThenInclude(det => det!.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Where(dev => dev.FechaDevolucion >= desde && dev.FechaDevolucion <= hasta)
                .OrderByDescending(dev => dev.FechaDevolucion)
                .ToListAsync();

            var mantenimientos = await _context.Mantenimiento
                .Include(m => m.Vestido)
                .Where(m => m.FechaInicio >= desde && m.FechaInicio <= hasta)
                .OrderByDescending(m => m.FechaInicio)
                .ToListAsync();

            var ingresosBrutos = pagos
                .Where(p => p.Concepto != "DEVOLUCION_GARANTIA")
                .Sum(p => p.Monto);

            var devolucionesGarantia = pagos
                .Where(p => p.Concepto == "DEVOLUCION_GARANTIA")
                .Sum(p => p.Monto);

            var pagosPorConcepto = pagos
                .GroupBy(p => p.Concepto)
                .Select(g => new ReporteConceptoItem
                {
                    Concepto = g.Key,
                    Cantidad = g.Count(),
                    Total = g.Sum(x => x.Monto)
                })
                .OrderByDescending(x => x.Total)
                .ToList();

            var pagosPorMetodo = pagos
                .Where(p => p.Concepto != "DEVOLUCION_GARANTIA")
                .GroupBy(p => p.MetodoPago)
                .Select(g => new ReporteMetodoPagoItem
                {
                    MetodoPago = g.Key,
                    Cantidad = g.Count(),
                    Total = g.Sum(x => x.Monto)
                })
                .OrderByDescending(x => x.Total)
                .ToList();

            var objetosBucket = await _storage.ListarObjetosAsync();

            var topVestidos = detalles
                .Where(d => d.Vestido != null)
                .GroupBy(d => d.Vestido!)
                .Select(g => new ReporteTopVestidoItem
                {
                    IdVestido = g.Key.IdVestido,
                    Codigo = g.Key.Codigo,
                    Nombre = g.Key.Nombre,
                    FotoStorage = _storage.ObtenerRutaImagen(_storage.ResolverNombreObjeto(g.Key, objetosBucket)),
                    VecesAlquilado = g.Count(),
                    IngresoGenerado = g.Sum(x => x.Subtotal)
                })
                .OrderByDescending(x => x.VecesAlquilado)
                .ThenByDescending(x => x.IngresoGenerado)
                .Take(6)
                .ToList();

            var vm = new ReporteViewModel
            {
                FechaDesde = desde,
                FechaHasta = hasta,
                TotalAlquileres = alquileres.Count,
                TotalDetallesAlquiler = detalles.Count,
                IngresosBrutosPagos = ingresosBrutos,
                DevolucionesGarantia = devolucionesGarantia,
                TotalMultasRegistradas = devoluciones.Sum(d => d.TotalMulta),
                CostoMantenimientos = mantenimientos.Sum(m => m.Costo),
                PagosPorConcepto = pagosPorConcepto,
                PagosPorMetodo = pagosPorMetodo,
                TopVestidos = topVestidos,
                Pagos = pagos,
                Alquileres = alquileres,
                Devoluciones = devoluciones,
                Mantenimientos = mantenimientos
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> ExportarCsv(DateOnly? fechaDesde, DateOnly? fechaHasta)
        {
            var (desde, hasta) = NormalizarRango(fechaDesde, fechaHasta);
            var desdeDt = desde.ToDateTime(TimeOnly.MinValue);
            var hastaDt = hasta.ToDateTime(TimeOnly.MaxValue);

            var pagos = await _context.Pago
                .Include(p => p.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Where(p => p.FechaPago >= desdeDt && p.FechaPago <= hastaDt)
                .OrderByDescending(p => p.FechaPago)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("IdPago,FechaPago,IdAlquiler,Cliente,Concepto,MetodoPago,Monto,Referencia");

            foreach (var p in pagos)
            {
                var cliente = p.Alquiler?.Cliente != null
                    ? $"{p.Alquiler.Cliente.Nombres} {p.Alquiler.Cliente.Apellidos}".Replace(",", " ")
                    : "Sin cliente";
                var referencia = (p.Referencia ?? "").Replace(",", " ");
                sb.AppendLine($"{p.IdPago},{p.FechaPago:yyyy-MM-dd HH:mm},{p.IdAlquiler},{cliente},{p.Concepto},{p.MetodoPago},{p.Monto:F2},{referencia}");
            }

            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"Reporte_TiendaVestidos_{desde:yyyyMMdd}_{hasta:yyyyMMdd}.csv");
        }
    }
}
