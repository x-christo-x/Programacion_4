using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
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
            // Materializar todos los alquileres con sus empleados
            var alquileres = await _context.Alquiler
                .Include(a => a.Empleado)
                .Where(a => a.Empleado != null)
                .ToListAsync();

            // Diccionario para acumular datos por empleado
            var reporteDiccionario = new Dictionary<int, EmpleadoAlquilerViewModel>();

            foreach (var alquiler in alquileres)
            {
                int empleadoId = alquiler.Empleado.IdEmpleado;
                string nombreEmpleado = alquiler.Empleado.Nombres;

                if (!reporteDiccionario.ContainsKey(empleadoId))
                {
                    reporteDiccionario[empleadoId] = new EmpleadoAlquilerViewModel
                    {
                        EmpleadoNombre = nombreEmpleado,
                        TotalAlquileres = 0,
                        TotalVestidos = 0
                    };
                }

                reporteDiccionario[empleadoId].TotalAlquileres++;

                // Consultar DetalleAlquiler por IdAlquiler (no hay navegación directa en el modelo)
                var countVestidos = await _context.DetalleAlquiler
                    .CountAsync(d => d.IdAlquiler == alquiler.IdAlquiler && d.Estado != "CANCELADO");

                reporteDiccionario[empleadoId].TotalVestidos += countVestidos;
            }

            // Convertir a lista ordenada
            var reporte = reporteDiccionario
                .Values
                .OrderByDescending(e => e.TotalAlquileres)
                .ToList();

            return View(reporte);
        }
    }

    public class EmpleadoAlquilerViewModel
    {
        public string EmpleadoNombre { get; set; } = string.Empty;
        public int TotalAlquileres { get; set; }
        public int TotalVestidos { get; set; }
    }
}