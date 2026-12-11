using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    public class ReporteController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public ReporteController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Reporte/EmpleadoAlquileres
        public async Task<IActionResult> EmpleadoAlquileres()
        {
            var reporte = await _context.Alquiler
                .Include(a => a.Empleado)
                .GroupBy(a => a.EmpleadoId)
                .Select(g => new EmpleadoAlquilerViewModel
                {
                    EmpleadoNombre = g.Key != null ? _context.Empleado.FirstOrDefault(e => e.IdEmpleado == g.Key)?.Nombres : "Sin asignar",
                    TotalAlquileres = g.Count(),
                    TotalVestidos = g.Sum(a => a.DetalleAlquiler?.Count(d => d.Estado != "CANCELADO") ?? 0)
                })
                .OrderByDescending(e => e.TotalAlquileres)
                .ToListAsync();

            return View(reporte);
        }
    }

    public class EmpleadoAlquilerViewModel
    {
        public string EmpleadoNombre { get; set; }
        public int TotalAlquileres { get; set; }
        public int TotalVestidos { get; set; }
    }
}