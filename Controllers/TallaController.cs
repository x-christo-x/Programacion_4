using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;
using Microsoft.EntityFrameworkCore;

namespace TiendaVestidos.Controllers
{
    [Authorize(Roles = "Admin")]
    public class TallaController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public TallaController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Talla
        public async Task<IActionResult> Index()
        {
            return View(await _context.Talla.ToListAsync());
        }

        // GET: Talla/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var talla = await _context.Talla.FindAsync(id);
            if (talla == null)
            {
                return NotFound();
            }

            return View(talla);
        }

        // GET: Talla/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Talla/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("IdTalla,Nombre")] Talla talla)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(talla);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Talla registrada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            return View(talla);
        }

        // GET: Talla/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var talla = await _context.Talla.FindAsync(id);
            if (talla == null)
            {
                return NotFound();
            }
            return View(talla);
        }

        // POST: Talla/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdTalla,Nombre")] Talla talla)
        {
            if (id != talla.IdTalla)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(talla);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Talla actualizada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!TallaExists(talla.IdTalla))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            return View(talla);
        }

        // GET: Talla/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var talla = await _context.Talla.FindAsync(id);
            if (talla == null)
            {
                return NotFound();
            }

            return View(talla);
        }

        // POST: Talla/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var talla = await _context.Talla.FindAsync(id);
            if (talla != null)
            {
                try
                {
                    _context.Talla.Remove(talla);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Talla eliminada correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool TallaExists(int id)
        {
            return _context.Talla.Any(e => e.IdTalla == id);
        }
    }
}