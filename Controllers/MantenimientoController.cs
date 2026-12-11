using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    [Authorize(Roles = "Admin,Empleado")]
    public class MantenimientoController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public MantenimientoController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Mantenimiento
        public async Task<IActionResult> Index()
        {
            var context = _context.Mantenimiento
                .Include(m => m.Vestido)
                .OrderByDescending(m => m.FechaInicio);
            return View(await context.ToListAsync());
        }

        // GET: Mantenimiento/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var mantenimiento = await _context.Mantenimiento.Include(m => m.Vestido).FirstOrDefaultAsync(m => m.IdMantenimiento == id);
            if (mantenimiento == null)
            {
                return NotFound();
            }

            return View(mantenimiento);
        }

        private void CargarCombos(Mantenimiento? mantenimiento = null)
        {
            var vestidos = _context.Vestido
                .OrderBy(v => v.Codigo)
                .Select(v => new { v.IdVestido, Descripcion = v.Codigo + " - " + v.Nombre + " (" + v.Estado + ")" })
                .ToList();

            ViewData["Vestidos"] = new SelectList(vestidos, "IdVestido", "Descripcion", mantenimiento?.IdVestido);
            ViewData["Tipos"] = new SelectList(new[] { "LAVADO", "REPARACION", "AJUSTE" }, mantenimiento?.Tipo ?? "LAVADO");
            ViewData["Estados"] = new SelectList(new[] { "PENDIENTE", "EN_PROCESO", "FINALIZADO" }, mantenimiento?.Estado ?? "PENDIENTE");
        }

        private void ValidarMantenimiento(Mantenimiento mantenimiento)
        {
            if (mantenimiento.FechaFin.HasValue && mantenimiento.FechaFin.Value < mantenimiento.FechaInicio)
            {
                ModelState.AddModelError(nameof(mantenimiento.FechaFin), "La fecha de fin no puede ser anterior a la fecha de inicio.");
            }
            if (mantenimiento.Costo < 0)
            {
                ModelState.AddModelError(nameof(mantenimiento.Costo), "El costo no puede ser negativo.");
            }
        }

        private async Task SincronizarEstadoVestidoAsync(Mantenimiento mantenimiento)
        {
            var vestido = await _context.Vestido.FindAsync(mantenimiento.IdVestido);
            if (vestido == null || vestido.Estado == "BAJA")
            {
                return;
            }

            if (mantenimiento.Estado == "PENDIENTE" || mantenimiento.Estado == "EN_PROCESO")
            {
                vestido.Estado = "MANTENIMIENTO";
            }
            else if (mantenimiento.Estado == "FINALIZADO")
            {
                var otrosActivos = await _context.Mantenimiento
                    .AnyAsync(m => m.IdVestido == mantenimiento.IdVestido
                                   && m.IdMantenimiento != mantenimiento.IdMantenimiento
                                   && m.Estado != "FINALIZADO");
                if (!otrosActivos)
                {
                    vestido.Estado = "OPERATIVO";
                }
            }
        }

        // GET: Mantenimiento/Create
        public IActionResult Create(int? idVestido = null)
        {
            var modelo = new Mantenimiento
            {
                IdVestido = idVestido ?? 0,
                Tipo = "LAVADO",
                Estado = "PENDIENTE",
                FechaInicio = DateOnly.FromDateTime(DateTime.Now)
            };
            CargarCombos(modelo);
            return View(modelo);
        }

        // POST: Mantenimiento/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("IdMantenimiento,IdVestido,Tipo,FechaInicio,FechaFin,Costo,Descripcion,Estado")] Mantenimiento mantenimiento)
        {
            ValidarMantenimiento(mantenimiento);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(mantenimiento);
                    await SincronizarEstadoVestidoAsync(mantenimiento);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Mantenimiento registrado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(mantenimiento);
            return View(mantenimiento);
        }

        // GET: Mantenimiento/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var mantenimiento = await _context.Mantenimiento.Include(m => m.Vestido).FirstOrDefaultAsync(m => m.IdMantenimiento == id);
            if (mantenimiento == null)
            {
                return NotFound();
            }
            CargarCombos(mantenimiento);
            return View(mantenimiento);
        }

        // POST: Mantenimiento/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdMantenimiento,IdVestido,Tipo,FechaInicio,FechaFin,Costo,Descripcion,Estado")] Mantenimiento mantenimiento)
        {
            if (id != mantenimiento.IdMantenimiento)
            {
                return NotFound();
            }

            ValidarMantenimiento(mantenimiento);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(mantenimiento);
                    await SincronizarEstadoVestidoAsync(mantenimiento);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Mantenimiento actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!MantenimientoExists(mantenimiento.IdMantenimiento))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(mantenimiento);
            return View(mantenimiento);
        }

        // GET: Mantenimiento/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var mantenimiento = await _context.Mantenimiento.Include(m => m.Vestido).FirstOrDefaultAsync(m => m.IdMantenimiento == id);
            if (mantenimiento == null)
            {
                return NotFound();
            }

            return View(mantenimiento);
        }

        // POST: Mantenimiento/Delete/5
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var mantenimiento = await _context.Mantenimiento.FindAsync(id);
            if (mantenimiento != null)
            {
                try
                {
                    _context.Mantenimiento.Remove(mantenimiento);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Mantenimiento eliminado correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool MantenimientoExists(int id)
        {
            return _context.Mantenimiento.Any(e => e.IdMantenimiento == id);
        }
    }
}
