using Microsoft.AspNetCore.Authorization;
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
        private readonly IVestidoStorageService _storage;

        public VestidoController(TiendaVestidosContext context, IVestidoStorageService storage)
        {
            _context = context;
            _storage = storage;
        }

        // GET: Vestido/Archivo?nombre=1.webp
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Archivo(string? nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return NotFound();
            }

            var archivo = await _storage.DescargarArchivoAsync(nombre);
            if (archivo == null)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "public, max-age=3600";
            return File(archivo.Value.Bytes, archivo.Value.ContentType);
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
            var objetosBucket = await _storage.ListarObjetosAsync();

            var fotos = vestidos.ToDictionary(
                v => v.IdVestido,
                v => _storage.ObtenerRutaImagen(_storage.ResolverNombreObjeto(v, objetosBucket)));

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

            var objetosBucket = await _storage.ListarObjetosAsync();
            var fotoRuta = _storage.ObtenerRutaImagen(_storage.ResolverNombreObjeto(vestido, objetosBucket));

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
                FotoRuta = fotoRuta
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

            var objetosBucket = await _storage.ListarObjetosAsync();
            var objeto = _storage.ResolverNombreObjeto(vestido, objetosBucket);
            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(objeto);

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
            var (fotoOk, fotoError) = _storage.ValidarArchivo(foto);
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
                        var subida = await _storage.SubirFotoAsync(vestido.IdVestido, foto);
                        if (subida.Ok && !string.IsNullOrWhiteSpace(subida.NombreObjeto))
                        {
                            vestido.FotoStorage = subida.NombreObjeto;
                            await _context.SaveChangesAsync();
                        }
                        else
                        {
                            TempData["Warning"] = subida.Error ?? "Vestido registrado, pero no se pudo guardar la fotografía.";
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

            var objetosBucket = await _storage.ListarObjetosAsync();
            var objetoActual = _storage.ResolverNombreObjeto(vestido, objetosBucket);
            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(objetoActual);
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

            var (fotoOk, fotoError) = _storage.ValidarArchivo(foto);
            if (!fotoOk && fotoError != null)
            {
                ModelState.AddModelError(string.Empty, fotoError);
            }

            if (vestido.PrecioAlquiler <= 0)
            {
                ModelState.AddModelError(nameof(vestido.PrecioAlquiler), "El precio de alquiler debe ser mayor a 0.");
            }

            var fotoActual = await _context.Vestido
                .Where(v => v.IdVestido == id)
                .Select(v => v.FotoStorage)
                .FirstOrDefaultAsync();
            fotoActual = _storage.NormalizarNombreObjeto(fotoActual);

            if (ModelState.IsValid)
            {
                try
                {
                    vestido.FotoStorage = fotoActual;

                    if (eliminarFoto)
                    {
                        if (!string.IsNullOrWhiteSpace(fotoActual))
                        {
                            var otroUso = await _context.Vestido.AnyAsync(v => v.IdVestido != id && v.FotoStorage == fotoActual);
                            if (!otroUso)
                            {
                                await _storage.EliminarFotoAsync(fotoActual);
                            }
                        }
                        vestido.FotoStorage = null;
                    }

                    if (foto != null && foto.Length > 0)
                    {
                        var subida = await _storage.SubirFotoAsync(vestido.IdVestido, foto);
                        if (subida.Ok && !string.IsNullOrWhiteSpace(subida.NombreObjeto))
                        {
                            if (!string.IsNullOrEmpty(fotoActual) && !string.Equals(fotoActual, subida.NombreObjeto, StringComparison.OrdinalIgnoreCase))
                            {
                                var otroUso = await _context.Vestido.AnyAsync(v => v.IdVestido != id && v.FotoStorage == fotoActual);
                                if (!otroUso)
                                {
                                    await _storage.EliminarFotoAsync(fotoActual);
                                }
                            }
                            vestido.FotoStorage = subida.NombreObjeto;
                        }
                        else
                        {
                            TempData["Warning"] = subida.Error ?? "Vestido actualizado, pero no se pudo guardar la nueva fotografía.";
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

            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(fotoActual);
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

            var objetosBucket = await _storage.ListarObjetosAsync();
            var objeto = _storage.ResolverNombreObjeto(vestido, objetosBucket);
            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(objeto);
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
                    var fotoStorage = _storage.NormalizarNombreObjeto(vestido.FotoStorage);
                    _context.Vestido.Remove(vestido);
                    await _context.SaveChangesAsync();

                    if (!string.IsNullOrWhiteSpace(fotoStorage))
                    {
                        var otroUso = await _context.Vestido.AnyAsync(v => v.FotoStorage == fotoStorage);
                        if (!otroUso)
                        {
                            await _storage.EliminarFotoAsync(fotoStorage);
                        }
                    }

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
