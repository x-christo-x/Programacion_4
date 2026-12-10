using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    public class VestidoController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public VestidoController(TiendaVestidosContext context)
        {
            _context = context;
        }

        // GET: Vestido
        public async Task<IActionResult> Index(string? buscar, int? idCategoria, int? idTalla, int? idColor, string? estado)
        {
            var query = _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var term = buscar.Trim().ToLower();
                query = query.Where(v =>
                    v.Codigo.ToLower().Contains(term) ||
                    v.Nombre.ToLower().Contains(term) ||
                    (v.Descripcion != null && v.Descripcion.ToLower().Contains(term)));
            }

            if (idCategoria.HasValue)
                query = query.Where(v => v.IdCategoria == idCategoria.Value);

            if (idTalla.HasValue)
                query = query.Where(v => v.IdTalla == idTalla.Value);

            if (idColor.HasValue)
                query = query.Where(v => v.IdColor == idColor.Value);

            if (!string.IsNullOrWhiteSpace(estado))
                query = query.Where(v => v.Estado == estado);

            var vestidos = await query.OrderBy(v => v.Codigo).ToListAsync();

            var fotos = vestidos.ToDictionary(
                v => v.IdVestido,
                v => string.IsNullOrWhiteSpace(v.FotoUrl) ? null : v.FotoUrl);

            ViewData["Fotos"] = fotos;
            ViewData["Buscar"] = buscar;
            ViewData["FiltroCategoria"] = new SelectList(_context.Categoria.OrderBy(c => c.Nombre), "IdCategoria", "Nombre", idCategoria);
            ViewData["FiltroTalla"] = new SelectList(_context.Talla.OrderBy(t => t.Nombre), "IdTalla", "Nombre", idTalla);
            ViewData["FiltroColor"] = new SelectList(_context.Color.OrderBy(c => c.Nombre), "IdColor", "Nombre", idColor);
            ViewData["FiltroEstado"] = new SelectList(new[] { "OPERATIVO", "MANTENIMIENTO", "BAJA" }, estado);

            return View(vestidos);
        }

        // GET: Vestido/ObtenerDatos/5
        [HttpGet]
        public async Task<IActionResult> ObtenerDatos(int id)
        {
            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(v => v.IdVestido == id);

            if (vestido == null)
            {
                return NotFound();
            }

            return Json(new
            {
                vestido.IdVestido,
                vestido.Codigo,
                vestido.Nombre,
                vestido.PrecioAlquiler,
                vestido.Garantia,
                vestido.Estado,
                Categoria = vestido.Categoria?.Nombre,
                Talla = vestido.Talla?.Nombre,
                Color = vestido.Color?.Nombre,
                FotoUrl = string.IsNullOrWhiteSpace(vestido.FotoUrl) ? null : vestido.FotoUrl
            });
        }

        // GET: Vestido/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(m => m.IdVestido == id);
            if (vestido == null)
            {
                return NotFound();
            }

            ViewData["FotoUrl"] = string.IsNullOrWhiteSpace(vestido.FotoUrl) ? null : vestido.FotoUrl;
            ViewData["HistorialAlquileres"] = await _context.DetalleAlquiler
                .Include(d => d.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .Where(d => d.IdVestido == vestido.IdVestido)
                .OrderByDescending(d => d.FechaInicio)
                .Take(10)
                .ToListAsync();

            ViewData["HistorialMantenimientos"] = await _context.Mantenimiento
                .Where(m => m.IdVestido == vestido.IdVestido)
                .OrderByDescending(m => m.FechaInicio)
                .Take(10)
                .ToListAsync();

            return View(vestido);
        }

        private void CargarCombos(Vestido? vestido = null)
        {
            ViewData["Categorias"] = new SelectList(_context.Categoria.OrderBy(c => c.Nombre), "IdCategoria", "Nombre", vestido?.IdCategoria);
            ViewData["Tallas"] = new SelectList(_context.Talla.OrderBy(t => t.Nombre), "IdTalla", "Nombre", vestido?.IdTalla);
            ViewData["Colores"] = new SelectList(_context.Color.OrderBy(c => c.Nombre), "IdColor", "Nombre", vestido?.IdColor);
            ViewData["Estados"] = new SelectList(new[] { "OPERATIVO", "MANTENIMIENTO", "BAJA" }, vestido?.Estado ?? "OPERATIVO");
        }

        // GET: Vestido/Create
        public IActionResult Create()
        {
            CargarCombos();
            return View(new Vestido { Estado = "OPERATIVO", FechaAdquisicion = DateOnly.FromDateTime(DateTime.Now) });
        }

        // POST: Vestido/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("IdVestido,Codigo,Nombre,Descripcion,IdCategoria,IdTalla,IdColor,PrecioCompra,PrecioAlquiler,Garantia,FechaAdquisicion,Estado")] Vestido vestido,
            IFormFile? foto)
        {
            var (fotoOk, fotoError) = VestidoFotoHelper.ValidarFoto(foto);
            if (!fotoOk && fotoError != null)
            {
                ModelState.AddModelError(string.Empty, fotoError);
            }

            if (vestido.PrecioAlquiler <= 0)
            {
                ModelState.AddModelError(nameof(vestido.PrecioAlquiler), "El precio de alquiler debe ser mayor a 0.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(vestido);
                    await _context.SaveChangesAsync();

                    if (foto != null && foto.Length > 0)
                    {
                        var fotoUrl = await VestidoFotoHelper.GuardarFotoAsync(vestido.IdVestido, foto);
                        if (fotoUrl != null)
                        {
                            vestido.FotoUrl = fotoUrl;
                            await _context.SaveChangesAsync();
                        }
                        else
                        {
                            TempData["Warning"] = "Vestido registrado, pero no se pudo subir la foto a Supabase Storage.";
                        }
                    }

                    TempData["Success"] = "Vestido registrado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(vestido);
            return View(vestido);
        }

        // GET: Vestido/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(m => m.IdVestido == id);
            if (vestido == null)
            {
                return NotFound();
            }
            ViewData["FotoUrl"] = string.IsNullOrWhiteSpace(vestido.FotoUrl) ? null : vestido.FotoUrl;
            CargarCombos(vestido);
            return View(vestido);
        }

        // POST: Vestido/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("IdVestido,Codigo,Nombre,Descripcion,IdCategoria,IdTalla,IdColor,PrecioCompra,PrecioAlquiler,Garantia,FechaAdquisicion,Estado")] Vestido vestido,
            IFormFile? foto,
            bool eliminarFoto = false)
        {
            if (id != vestido.IdVestido)
            {
                return NotFound();
            }

            var (fotoOk, fotoError) = VestidoFotoHelper.ValidarFoto(foto);
            if (!fotoOk && fotoError != null)
            {
                ModelState.AddModelError(string.Empty, fotoError);
            }

            if (vestido.PrecioAlquiler <= 0)
            {
                ModelState.AddModelError(nameof(vestido.PrecioAlquiler), "El precio de alquiler debe ser mayor a 0.");
            }

            var fotoUrlActual = await _context.Vestido
                .Where(v => v.IdVestido == id)
                .Select(v => v.FotoUrl)
                .FirstOrDefaultAsync();

            if (ModelState.IsValid)
            {
                try
                {
                    vestido.FotoUrl = fotoUrlActual;

                    if (eliminarFoto)
                    {
                        await VestidoFotoHelper.EliminarFotoAsync(vestido.FotoUrl);
                        vestido.FotoUrl = null;
                    }

                    if (foto != null && foto.Length > 0)
                    {
                        var nuevaUrl = await VestidoFotoHelper.GuardarFotoAsync(vestido.IdVestido, foto);
                        if (nuevaUrl != null)
                        {
                            // Si antes tenía otra extensión en el bucket, eliminar el objeto anterior
                            var objAnterior = VestidoFotoHelper.ObtenerNombreObjetoDesdeUrl(vestido.FotoUrl);
                            var objNuevo = VestidoFotoHelper.ObtenerNombreObjetoDesdeUrl(nuevaUrl);
                            if (!string.IsNullOrEmpty(objAnterior) && !string.Equals(objAnterior, objNuevo, StringComparison.OrdinalIgnoreCase))
                            {
                                await VestidoFotoHelper.EliminarFotoAsync(vestido.FotoUrl);
                            }

                            vestido.FotoUrl = nuevaUrl;
                        }
                        else
                        {
                            TempData["Warning"] = "Vestido actualizado, pero no se pudo subir la nueva foto a Supabase Storage.";
                        }
                    }

                    _context.Update(vestido);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Vestido actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!VestidoExists(vestido.IdVestido))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            ViewData["FotoUrl"] = string.IsNullOrWhiteSpace(fotoUrlActual) ? null : fotoUrlActual;
            CargarCombos(vestido);
            return View(vestido);
        }

        // GET: Vestido/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(m => m.IdVestido == id);
            if (vestido == null)
            {
                return NotFound();
            }

            ViewData["FotoUrl"] = string.IsNullOrWhiteSpace(vestido.FotoUrl) ? null : vestido.FotoUrl;
            return View(vestido);
        }

        // POST: Vestido/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var vestido = await _context.Vestido.FindAsync(id);
            if (vestido != null)
            {
                try
                {
                    var fotoUrl = vestido.FotoUrl;
                    _context.Vestido.Remove(vestido);
                    await _context.SaveChangesAsync();
                    await VestidoFotoHelper.EliminarFotoAsync(fotoUrl);
                    TempData["Success"] = "Vestido eliminado correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool VestidoExists(int id)
        {
            return _context.Vestido.Any(e => e.IdVestido == id);
        }
    }
}
