using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    [Authorize(Roles = "Admin,Empleado")]
    public class DetalleAlquilerController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public DetalleAlquilerController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: DetalleAlquiler
        public async Task<IActionResult> Index()
        {
            var context = _context.DetalleAlquiler
                .Include(d => d.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Include(d => d.Vestido)
                .OrderByDescending(d => d.IdDetalle);
            return View(await context.ToListAsync());
        }

        // GET: DetalleAlquiler/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var detalleAlquiler = await _context.DetalleAlquiler
                .Include(d => d.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Include(d => d.Vestido)
                .FirstOrDefaultAsync(m => m.IdDetalle == id);
            if (detalleAlquiler == null)
            {
                return NotFound();
            }

            return View(detalleAlquiler);
        }

        private void CargarCombos(DetalleAlquiler? detalle = null)
        {
            var alquileres = _context.Alquiler
                .Include(a => a.Cliente)
                .OrderByDescending(a => a.IdAlquiler)
                .Select(a => new
                {
                    a.IdAlquiler,
                    Descripcion = a.Codigo + " (#" + a.IdAlquiler + ") - "
                                  + (a.Cliente != null ? a.Cliente.Nombres + " " + a.Cliente.Apellidos : "Sin cliente")
                                  + " (" + a.FechaRegistro.ToString("dd/MM/yyyy") + " - " + a.Estado + ")"
                })
                .ToList();

            var vestidos = _context.Vestido
                .OrderBy(v => v.Codigo)
                .Select(v => new
                {
                    v.IdVestido,
                    Descripcion = v.Codigo + " - " + v.Nombre + " (Bs " + v.PrecioAlquiler.ToString("N2") + "/día | " + v.Estado + ")"
                })
                .ToList();

            ViewData["Alquileres"] = new SelectList(alquileres, "IdAlquiler", "Descripcion", detalle?.IdAlquiler);
            ViewData["Vestidos"] = new SelectList(vestidos, "IdVestido", "Descripcion", detalle?.IdVestido);
            ViewData["Estados"] = new SelectList(new[] { "RESERVADO", "ENTREGADO", "DEVUELTO", "CANCELADO" }, detalle?.Estado ?? "RESERVADO");
        }

        private async Task ValidarReglasDetalleAsync(DetalleAlquiler detalle, int? excluirIdDetalle = null)
        {
            if (detalle.FechaFin < detalle.FechaInicio)
            {
                ModelState.AddModelError(nameof(detalle.FechaFin), "La fecha de fin no puede ser anterior a la fecha de inicio.");
            }

            if (detalle.PrecioAlquiler <= 0)
            {
                ModelState.AddModelError(nameof(detalle.PrecioAlquiler), "El precio de alquiler debe ser mayor a 0.");
            }

            if (detalle.Descuento < 0 || detalle.Descuento > detalle.PrecioAlquiler)
            {
                ModelState.AddModelError(nameof(detalle.Descuento), "El descuento debe estar entre 0 y el precio de alquiler.");
            }

            if (detalle.Garantia < 0)
            {
                ModelState.AddModelError(nameof(detalle.Garantia), "La garantía no puede ser negativa.");
            }

            if (detalle.Estado != "CANCELADO")
            {
                var vestido = await _context.Vestido.FindAsync(detalle.IdVestido);
                if (vestido != null && vestido.Estado == "BAJA")
                {
                    ModelState.AddModelError(nameof(detalle.IdVestido), "Este vestido está dado de BAJA y no se puede alquilar.");
                }

                var existeCruce = await _context.DetalleAlquiler
                    .Where(d => d.IdVestido == detalle.IdVestido
                                && d.IdDetalle != (excluirIdDetalle ?? 0)
                                && (d.Estado == "RESERVADO" || d.Estado == "ENTREGADO")
                                && d.FechaInicio <= detalle.FechaFin
                                && d.FechaFin >= detalle.FechaInicio)
                    .AnyAsync();

                if (existeCruce)
                {
                    ModelState.AddModelError(string.Empty, "El vestido ya se encuentra reservado o entregado en el rango de fechas seleccionado.");
                }
            }
        }

        // GET: DetalleAlquiler/Create
        public IActionResult Create(int? idAlquiler = null)
        {
            var modelo = new DetalleAlquiler
            {
                IdAlquiler = idAlquiler ?? 0,
                FechaInicio = DateOnly.FromDateTime(DateTime.Now),
                FechaFin = DateOnly.FromDateTime(DateTime.Now.AddDays(2)),
                Estado = "RESERVADO"
            };
            CargarCombos(modelo);
            ViewData["VolverAlquiler"] = idAlquiler.HasValue;
            return View(modelo);
        }

        // POST: DetalleAlquiler/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("IdDetalle,IdAlquiler,IdVestido,FechaInicio,FechaFin,PrecioAlquiler,Descuento,Garantia,Estado")] DetalleAlquiler detalleAlquiler,
            bool volverAlquiler = false)
        {
            await ValidarReglasDetalleAsync(detalleAlquiler);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(detalleAlquiler);

                    var alquiler = await _context.Alquiler.FindAsync(detalleAlquiler.IdAlquiler);
                    if (alquiler != null && string.IsNullOrWhiteSpace(alquiler.Codigo))
                    {
                        alquiler.Codigo = CodigoTicketHelper.FormatearCodigoTicket(alquiler.IdAlquiler);
                    }

                    await _context.SaveChangesAsync();

                    var codigoTicket = alquiler?.Codigo ?? CodigoTicketHelper.FormatearCodigoTicket(detalleAlquiler.IdAlquiler);
                    TempData["Success"] = $"Vestido agregado al alquiler {codigoTicket}. Ticket generado.";
                    return RedirectToAction("Ticket", "Alquiler", new { id = detalleAlquiler.IdAlquiler });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            ViewData["VolverAlquiler"] = volverAlquiler;
            CargarCombos(detalleAlquiler);
            return View(detalleAlquiler);
        }

        // GET: DetalleAlquiler/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var detalleAlquiler = await _context.DetalleAlquiler
                .Include(d => d.Alquiler)
                .Include(d => d.Vestido)
                .FirstOrDefaultAsync(m => m.IdDetalle == id);
            if (detalleAlquiler == null)
            {
                return NotFound();
            }
            CargarCombos(detalleAlquiler);
            return View(detalleAlquiler);
        }

        // POST: DetalleAlquiler/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdDetalle,IdAlquiler,IdVestido,FechaInicio,FechaFin,PrecioAlquiler,Descuento,Garantia,Estado")] DetalleAlquiler detalleAlquiler)
        {
            if (id != detalleAlquiler.IdDetalle)
            {
                return NotFound();
            }

            await ValidarReglasDetalleAsync(detalleAlquiler, detalleAlquiler.IdDetalle);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(detalleAlquiler);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Detalle de alquiler actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!DetalleAlquilerExists(detalleAlquiler.IdDetalle))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(detalleAlquiler);
            return View(detalleAlquiler);
        }

        // GET: DetalleAlquiler/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var detalleAlquiler = await _context.DetalleAlquiler
                .Include(d => d.Alquiler)
                .Include(d => d.Vestido)
                .FirstOrDefaultAsync(m => m.IdDetalle == id);
            if (detalleAlquiler == null)
            {
                return NotFound();
            }

            return View(detalleAlquiler);
        }

        // POST: DetalleAlquiler/Delete/5
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var detalleAlquiler = await _context.DetalleAlquiler.FindAsync(id);
            if (detalleAlquiler != null)
            {
                try
                {
                    _context.DetalleAlquiler.Remove(detalleAlquiler);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Detalle de alquiler eliminado correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool DetalleAlquilerExists(int id)
        {
            return _context.DetalleAlquiler.Any(e => e.IdDetalle == id);
        }
    }
}
