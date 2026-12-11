using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    [Authorize(Roles = "Admin,Empleado")]
    public class DevolucionController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public DevolucionController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Devolucion
        public async Task<IActionResult> Index()
        {
            var context = _context.Devolucion
                .Include(d => d.Detalle)
                .ThenInclude(det => det!.Vestido)
                .Include(d => d.Detalle)
                .ThenInclude(det => det!.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .OrderByDescending(d => d.FechaDevolucion);
            return View(await context.ToListAsync());
        }

        // GET: Devolucion/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var devolucion = await _context.Devolucion
                .Include(d => d.Detalle)
                .ThenInclude(det => det!.Vestido)
                .Include(d => d.Detalle)
                .ThenInclude(det => det!.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .FirstOrDefaultAsync(m => m.IdDevolucion == id);
            if (devolucion == null)
            {
                return NotFound();
            }

            return View(devolucion);
        }

        // GET: Devolucion/ObtenerDatosDetalle/5
        [HttpGet]
        public async Task<IActionResult> ObtenerDatosDetalle(int idDetalle)
        {
            var detalle = await _context.DetalleAlquiler
                .Include(d => d.Vestido)
                .Include(d => d.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .FirstOrDefaultAsync(d => d.IdDetalle == idDetalle);

            if (detalle == null)
            {
                return NotFound();
            }

            var hoy = DateOnly.FromDateTime(DateTime.Now);
            var diasRetraso = hoy > detalle.FechaFin ? hoy.DayNumber - detalle.FechaFin.DayNumber : 0;

            return Json(new
            {
                detalle.IdDetalle,
                detalle.IdAlquiler,
                Vestido = detalle.Vestido != null ? $"{detalle.Vestido.Codigo} - {detalle.Vestido.Nombre}" : "Vestido",
                Cliente = detalle.Alquiler?.Cliente != null ? $"{detalle.Alquiler.Cliente.Nombres} {detalle.Alquiler.Cliente.Apellidos}" : "Cliente",
                FechaInicio = detalle.FechaInicio.ToString("yyyy-MM-dd"),
                FechaFin = detalle.FechaFin.ToString("yyyy-MM-dd"),
                detalle.Garantia,
                DiasRetraso = diasRetraso
            });
        }

        private void CargarCombos(Devolucion? devolucion = null)
        {
            var devueltosIds = _context.Devolucion
                .Select(dev => dev.IdDetalle)
                .ToList();

            var detalles = _context.DetalleAlquiler
                .Include(d => d.Vestido)
                .Include(d => d.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Where(d => (!devueltosIds.Contains(d.IdDetalle) && d.Estado != "CANCELADO")
                            || (devolucion != null && d.IdDetalle == devolucion.IdDetalle))
                .OrderByDescending(d => d.IdDetalle)
                .Select(d => new
                {
                    d.IdDetalle,
                    Descripcion = (d.Alquiler != null ? d.Alquiler.Codigo : "#" + d.IdAlquiler) + " | "
                                  + (d.Alquiler != null && d.Alquiler.Cliente != null ? d.Alquiler.Cliente.Nombres + " " + d.Alquiler.Cliente.Apellidos + " - " : "")
                                  + (d.Vestido != null ? d.Vestido.Codigo + " " + d.Vestido.Nombre : "Vestido")
                                  + " (" + d.FechaInicio.ToString("dd/MM/yyyy") + " - " + d.FechaFin.ToString("dd/MM/yyyy") + ")"
                })
                .ToList();

            ViewData["IdDetalle"] = new SelectList(detalles, "IdDetalle", "Descripcion", devolucion?.IdDetalle);
            ViewData["EstadoVestido"] = new SelectList(new[] { "BUENO", "MANCHADO", "DANADO" }, devolucion?.EstadoVestido ?? "BUENO");
        }

        // GET: Devolucion/Create
        public IActionResult Create(int? idDetalle = null, bool volverAlquiler = false)
        {
            var modelo = new Devolucion
            {
                IdDetalle = idDetalle ?? 0,
                FechaDevolucion = DateOnly.FromDateTime(DateTime.Now),
                EstadoVestido = "BUENO",
                MultaRetraso = 0,
                MultaDanio = 0
            };
            CargarCombos(modelo);
            ViewData["VolverAlquiler"] = volverAlquiler;
            return View(modelo);
        }

        // POST: Devolucion/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("IdDevolucion,IdDetalle,FechaDevolucion,EstadoVestido,MultaRetraso,MultaDanio,Observaciones")] Devolucion devolucion,
            bool volverAlquiler = false)
        {
            if (devolucion.MultaRetraso < 0)
            {
                ModelState.AddModelError(nameof(devolucion.MultaRetraso), "La multa por retraso no puede ser negativa.");
            }
            if (devolucion.MultaDanio < 0)
            {
                ModelState.AddModelError(nameof(devolucion.MultaDanio), "La multa por daño no puede ser negativa.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(devolucion);

                    var detalle = await _context.DetalleAlquiler
                        .Include(d => d.Vestido)
                        .FirstOrDefaultAsync(d => d.IdDetalle == devolucion.IdDetalle);

                    string notaExtra = string.Empty;
                    if (detalle != null)
                    {
                        detalle.Estado = "DEVUELTO";

                        if ((devolucion.EstadoVestido == "MANCHADO" || devolucion.EstadoVestido == "DANADO")
                            && detalle.Vestido != null && detalle.Vestido.Estado != "BAJA")
                        {
                            detalle.Vestido.Estado = "MANTENIMIENTO";
                            notaExtra = " El vestido pasó automáticamente a estado MANTENIMIENTO.";
                        }

                        var otrosPendientes = await _context.DetalleAlquiler
                            .AnyAsync(d => d.IdAlquiler == detalle.IdAlquiler
                                           && d.IdDetalle != detalle.IdDetalle
                                           && d.Estado != "DEVUELTO"
                                           && d.Estado != "CANCELADO");

                        if (!otrosPendientes)
                        {
                            var alquiler = await _context.Alquiler.FindAsync(detalle.IdAlquiler);
                            if (alquiler != null && alquiler.Estado != "CANCELADO")
                            {
                                alquiler.Estado = "FINALIZADO";
                                notaExtra += " El alquiler se marcó como FINALIZADO.";
                            }
                        }
                    }

                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Devolución registrada correctamente." + notaExtra;

                    if (volverAlquiler && detalle != null)
                    {
                        return RedirectToAction("Details", "Alquiler", new { id = detalle.IdAlquiler });
                    }
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            ViewData["VolverAlquiler"] = volverAlquiler;
            CargarCombos(devolucion);
            return View(devolucion);
        }

        // GET: Devolucion/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var devolucion = await _context.Devolucion
                .Include(d => d.Detalle)
                .ThenInclude(d => d!.Vestido)
                .FirstOrDefaultAsync(m => m.IdDevolucion == id);
            if (devolucion == null)
            {
                return NotFound();
            }
            CargarCombos(devolucion);
            return View(devolucion);
        }

        // POST: Devolucion/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdDevolucion,IdDetalle,FechaDevolucion,EstadoVestido,MultaRetraso,MultaDanio,Observaciones")] Devolucion devolucion)
        {
            if (id != devolucion.IdDevolucion)
            {
                return NotFound();
            }

            if (devolucion.MultaRetraso < 0)
            {
                ModelState.AddModelError(nameof(devolucion.MultaRetraso), "La multa por retraso no puede ser negativa.");
            }
            if (devolucion.MultaDanio < 0)
            {
                ModelState.AddModelError(nameof(devolucion.MultaDanio), "La multa por daño no puede ser negativa.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(devolucion);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Devolución actualizada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!DevolucionExists(devolucion.IdDevolucion))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(devolucion);
            return View(devolucion);
        }

        // GET: Devolucion/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var devolucion = await _context.Devolucion
                .Include(d => d.Detalle)
                .ThenInclude(d => d!.Vestido)
                .FirstOrDefaultAsync(m => m.IdDevolucion == id);
            if (devolucion == null)
            {
                return NotFound();
            }

            return View(devolucion);
        }

        // POST: Devolucion/Delete/5
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var devolucion = await _context.Devolucion.FindAsync(id);
            if (devolucion != null)
            {
                try
                {
                    _context.Devolucion.Remove(devolucion);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Devolución eliminada correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool DevolucionExists(int id)
        {
            return _context.Devolucion.Any(e => e.IdDevolucion == id);
        }
    }
}
