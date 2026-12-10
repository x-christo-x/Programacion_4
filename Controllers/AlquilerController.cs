using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;
using TiendaVestidos.Models.ViewModels;

namespace TiendaVestidos.Controllers
{
    public class AlquilerController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public AlquilerController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Alquiler
        public async Task<IActionResult> Index(string? buscar, string? estado)
        {
            var query = _context.Alquiler
                .Include(a => a.Cliente)
                .Include(a => a.Empleado)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var term = buscar.Trim().ToLower();
                query = query.Where(a =>
                    (a.Cliente != null && (
                        a.Cliente.Nombres.ToLower().Contains(term) ||
                        a.Cliente.Apellidos.ToLower().Contains(term) ||
                        a.Cliente.Ci.ToLower().Contains(term))) ||
                    a.IdAlquiler.ToString() == term);
            }

            if (!string.IsNullOrWhiteSpace(estado))
            {
                query = query.Where(a => a.Estado == estado);
            }

            var alquileres = await query.OrderByDescending(a => a.FechaRegistro).ToListAsync();

            var lista = new List<AlquilerListaItemViewModel>();
            foreach (var alq in alquileres)
            {
                var cantidad = await _context.DetalleAlquiler
                    .CountAsync(d => d.IdAlquiler == alq.IdAlquiler && d.Estado != "CANCELADO");
                var finanzas = await AlquilerFinanzasHelper.CalcularResumenAsync(_context, alq.IdAlquiler)
                    ?? new ResumenFinancieroAlquiler();

                lista.Add(new AlquilerListaItemViewModel
                {
                    Alquiler = alq,
                    CantidadVestidos = cantidad,
                    Finanzas = finanzas
                });
            }

            ViewData["Buscar"] = buscar;
            ViewData["FiltroEstado"] = new SelectList(new[] { "RESERVADO", "ENTREGADO", "FINALIZADO", "CANCELADO" }, estado);

            if (lista.Count == 0 && string.IsNullOrWhiteSpace(buscar) && string.IsNullOrWhiteSpace(estado))
            {
                ViewData["EmptyState"] = "No hay alquileres registrados en el sistema.";
            }

            return View(lista);
        }

        // GET: Alquiler/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var alquiler = await _context.Alquiler
                .Include(a => a.Cliente)
                .Include(a => a.Empleado)
                .FirstOrDefaultAsync(m => m.IdAlquiler == id);

            if (alquiler == null)
            {
                return NotFound();
            }

            var detalles = await _context.DetalleAlquiler
                .Include(d => d.Vestido)
                .Where(d => d.IdAlquiler == alquiler.IdAlquiler)
                .OrderBy(d => d.IdDetalle)
                .ToListAsync();

            var detalleIds = detalles.Select(d => d.IdDetalle).ToList();

            var pagos = await _context.Pago
                .Where(p => p.IdAlquiler == alquiler.IdAlquiler)
                .OrderByDescending(p => p.FechaPago)
                .ToListAsync();

            var devoluciones = await _context.Devolucion
                .Include(dev => dev.Detalle)
                .ThenInclude(d => d!.Vestido)
                .Where(dev => detalleIds.Contains(dev.IdDetalle))
                .OrderByDescending(dev => dev.FechaDevolucion)
                .ToListAsync();

            var fotos = detalles
                .Where(d => d.Vestido != null)
                .GroupBy(d => d.IdVestido)
                .ToDictionary(
                    g => g.Key,
                    g => string.IsNullOrWhiteSpace(g.First().Vestido!.FotoUrl) ? null : g.First().Vestido!.FotoUrl);

            var finanzas = await AlquilerFinanzasHelper.CalcularResumenAsync(_context, alquiler.IdAlquiler)
                ?? new ResumenFinancieroAlquiler();

            var vm = new AlquilerDetalleCompletoViewModel
            {
                Alquiler = alquiler,
                Detalles = detalles,
                Pagos = pagos,
                Devoluciones = devoluciones,
                FotosPorVestido = fotos,
                Finanzas = finanzas
            };

            return View(vm);
        }

        // POST: Alquiler/CambiarEstado/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, string nuevoEstado)
        {
            var estadosValidos = new[] { "RESERVADO", "ENTREGADO", "FINALIZADO", "CANCELADO" };
            if (!estadosValidos.Contains(nuevoEstado))
            {
                TempData["Error"] = "Estado de alquiler no válido.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var alquiler = await _context.Alquiler.FindAsync(id);
            if (alquiler == null)
            {
                return NotFound();
            }

            try
            {
                alquiler.Estado = nuevoEstado;

                if (nuevoEstado == "ENTREGADO")
                {
                    var detallesReservados = await _context.DetalleAlquiler
                        .Where(d => d.IdAlquiler == id && d.Estado == "RESERVADO")
                        .ToListAsync();
                    foreach (var det in detallesReservados)
                    {
                        det.Estado = "ENTREGADO";
                    }
                }
                else if (nuevoEstado == "CANCELADO")
                {
                    var detallesPendientes = await _context.DetalleAlquiler
                        .Where(d => d.IdAlquiler == id && (d.Estado == "RESERVADO" || d.Estado == "ENTREGADO"))
                        .ToListAsync();
                    foreach (var det in detallesPendientes)
                    {
                        det.Estado = "CANCELADO";
                    }
                }

                await _context.SaveChangesAsync();
                TempData["Success"] = $"Estado del alquiler actualizado a {nuevoEstado}.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        private void CargarCombos(Alquiler? alquiler = null)
        {
            var clientes = _context.Cliente
                .Where(c => c.Activo || (alquiler != null && c.IdCliente == alquiler.IdCliente))
                .OrderBy(c => c.Nombres)
                .Select(c => new { c.IdCliente, NombreCompleto = c.Nombres + " " + c.Apellidos + " (" + c.Ci + ")" })
                .ToList();
            var empleados = _context.Empleado
                .Where(e => e.Activo || (alquiler != null && e.IdEmpleado == alquiler.IdEmpleado))
                .OrderBy(e => e.Nombres)
                .Select(e => new { e.IdEmpleado, NombreCompleto = e.Nombres + " " + e.Apellidos })
                .ToList();

            ViewData["Clientes"] = new SelectList(clientes, "IdCliente", "NombreCompleto", alquiler?.IdCliente);
            ViewData["Empleados"] = new SelectList(empleados, "IdEmpleado", "NombreCompleto", alquiler?.IdEmpleado);
            ViewData["Estados"] = new SelectList(new[] { "RESERVADO", "ENTREGADO", "FINALIZADO", "CANCELADO" }, alquiler?.Estado ?? "RESERVADO");
        }

        // GET: Alquiler/Create
        public IActionResult Create()
        {
            CargarCombos();
            return View(new Alquiler { FechaRegistro = DateTime.Now, Estado = "RESERVADO" });
        }

        // POST: Alquiler/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("IdAlquiler,IdCliente,IdEmpleado,FechaRegistro,Estado,Observaciones")] Alquiler alquiler)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(alquiler);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Alquiler registrado. Ahora puedes agregar los vestidos y pagos.";
                    return RedirectToAction(nameof(Details), new { id = alquiler.IdAlquiler });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(alquiler);
            return View(alquiler);
        }

        // GET: Alquiler/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var alquiler = await _context.Alquiler
                .Include(a => a.Cliente)
                .Include(a => a.Empleado)
                .FirstOrDefaultAsync(m => m.IdAlquiler == id);
            if (alquiler == null)
            {
                return NotFound();
            }
            CargarCombos(alquiler);
            return View(alquiler);
        }

        // POST: Alquiler/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdAlquiler,IdCliente,IdEmpleado,FechaRegistro,Estado,Observaciones")] Alquiler alquiler)
        {
            if (id != alquiler.IdAlquiler)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(alquiler);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Alquiler actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!AlquilerExists(alquiler.IdAlquiler))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(alquiler);
            return View(alquiler);
        }

        // GET: Alquiler/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var alquiler = await _context.Alquiler
                .Include(a => a.Cliente)
                .Include(a => a.Empleado)
                .FirstOrDefaultAsync(m => m.IdAlquiler == id);
            if (alquiler == null)
            {
                return NotFound();
            }

            return View(alquiler);
        }

        // POST: Alquiler/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var alquiler = await _context.Alquiler.FindAsync(id);
            if (alquiler != null)
            {
                try
                {
                    _context.Alquiler.Remove(alquiler);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Alquiler eliminado correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool AlquilerExists(int id)
        {
            return _context.Alquiler.Any(e => e.IdAlquiler == id);
        }
    }
}
