using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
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
        [AllowAnonymous]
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
        [AllowAnonymous]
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
        [AllowAnonymous]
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

            if (User.IsInRole("Admin") || User.IsInRole("Empleado"))
            {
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
            }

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
        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            CargarCombos();
            return View(new Vestido { Estado = "OPERATIVO", FechaAdquisicion = DateOnly.FromDateTime(DateTime.Now) });
        }

        // POST: Vestido/Create
        [Authorize(Roles = "Admin")]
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
        [Authorize(Roles = "Admin")]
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
        [Authorize(Roles = "Admin")]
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
        [Authorize(Roles = "Admin")]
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
        [Authorize(Roles = "Admin")]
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

        // GET: Vestido/Reservar/5
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        [HttpGet]
        public async Task<IActionResult> Reservar(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(v => v.IdVestido == id);

            if (vestido == null)
            {
                return NotFound();
            }

            if (vestido.Estado != "OPERATIVO")
            {
                TempData["Error"] = "Este vestido no está disponible para reservar en este momento.";
                return RedirectToAction(nameof(Details), new { id = vestido.IdVestido });
            }

            string? direccionCliente = null;
            if (User.IsInRole("Cliente") && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idCli))
            {
                direccionCliente = await _context.Cliente
                    .Where(c => c.IdCliente == idCli)
                    .Select(c => c.Direccion)
                    .FirstOrDefaultAsync();
            }

            var objetosBucket = await _storage.ListarObjetosAsync();
            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(_storage.ResolverNombreObjeto(vestido, objetosBucket));
            ViewData["Vestido"] = vestido;

            var hoy = DateOnly.FromDateTime(DateTime.Now);
            return View(new ReservarVestidoViewModel
            {
                IdVestido = vestido.IdVestido,
                FechaInicio = hoy.AddDays(1),
                FechaFin = hoy.AddDays(2),
                Modalidad = "RECOGER",
                DireccionEntrega = direccionCliente
            });
        }

        // POST: Vestido/Reservar
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reservar(ReservarVestidoViewModel model)
        {
            var vestido = await _context.Vestido
                .Include(v => v.Categoria)
                .Include(v => v.Talla)
                .Include(v => v.Color)
                .FirstOrDefaultAsync(v => v.IdVestido == model.IdVestido);

            if (vestido == null)
            {
                return NotFound();
            }

            if (vestido.Estado != "OPERATIVO")
            {
                ModelState.AddModelError(string.Empty, "Este vestido no se encuentra operativo para reserva.");
            }

            if (model.FechaFin < model.FechaInicio)
            {
                ModelState.AddModelError(nameof(model.FechaFin), "La fecha de devolución debe ser igual o posterior a la fecha de inicio.");
            }

            if (model.Modalidad == "ENTREGA" && string.IsNullOrWhiteSpace(model.DireccionEntrega))
            {
                ModelState.AddModelError(nameof(model.DireccionEntrega), "Ingresa la dirección para la entrega a domicilio.");
            }

            var ocupado = await _context.DetalleAlquiler.AnyAsync(d =>
                d.IdVestido == model.IdVestido &&
                (d.Estado == "RESERVADO" || d.Estado == "ENTREGADO") &&
                d.FechaInicio <= model.FechaFin &&
                d.FechaFin >= model.FechaInicio);

            if (ocupado)
            {
                ModelState.AddModelError(string.Empty, "El vestido ya tiene una reserva o alquiler en esas fechas.");
            }

            Cliente? cliente = null;
            if (User.IsInRole("Cliente") && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idCli))
            {
                cliente = await _context.Cliente.FirstOrDefaultAsync(c => c.IdCliente == idCli && c.Activo);
            }
            else
            {
                cliente = await _context.Cliente.Where(c => c.Activo).OrderBy(c => c.IdCliente).FirstOrDefaultAsync();
            }

            if (cliente == null)
            {
                ModelState.AddModelError(string.Empty, "No se encontró un cliente activo para asociar la reserva.");
            }

            var empleado = await _context.Empleado.Where(e => e.Activo).OrderBy(e => e.IdEmpleado).FirstOrDefaultAsync();
            if (empleado == null)
            {
                ModelState.AddModelError(string.Empty, "No hay un empleado activo disponible para registrar la reserva.");
            }

            if (ModelState.IsValid && cliente != null && empleado != null)
            {
                try
                {
                    var modalidadTexto = model.Modalidad == "ENTREGA"
                        ? $"Entrega a domicilio ({model.DireccionEntrega?.Trim()})"
                        : "Pasar a recoger en tienda";

                    var alquiler = new Alquiler
                    {
                        IdCliente = cliente.IdCliente,
                        IdEmpleado = empleado.IdEmpleado,
                        FechaRegistro = DateTime.Now,
                        Estado = "RESERVADO",
                        Observaciones = $"Reserva web · {modalidadTexto}" +
                            (string.IsNullOrWhiteSpace(model.Notas) ? "" : $" · {model.Notas.Trim()}")
                    };

                    var detalle = new DetalleAlquiler
                    {
                        IdVestido = vestido.IdVestido,
                        FechaInicio = model.FechaInicio,
                        FechaFin = model.FechaFin,
                        PrecioAlquiler = vestido.PrecioAlquiler,
                        Descuento = 0,
                        Garantia = vestido.Garantia,
                        Estado = "RESERVADO"
                    };

                    var strategy = _context.Database.CreateExecutionStrategy();
                    await strategy.ExecuteAsync(async () =>
                    {
                        await using var tx = await _context.Database.BeginTransactionAsync();

                        alquiler.Codigo = $"TMP-{Guid.NewGuid():N}"[..20];
                        _context.Alquiler.Add(alquiler);
                        await _context.SaveChangesAsync();

                        var numero = alquiler.IdAlquiler;
                        var candidato = CodigoTicketHelper.FormatearCodigoTicket(numero);
                        while (await _context.Alquiler.AnyAsync(a =>
                            a.IdAlquiler != alquiler.IdAlquiler &&
                            a.Codigo.ToLower() == candidato.ToLower()))
                        {
                            numero++;
                            candidato = CodigoTicketHelper.FormatearCodigoTicket(numero);
                        }

                        alquiler.Codigo = candidato;
                        await _context.SaveChangesAsync();

                        detalle.IdAlquiler = alquiler.IdAlquiler;
                        _context.DetalleAlquiler.Add(detalle);
                        await _context.SaveChangesAsync();

                        await tx.CommitAsync();
                    });

                    if (model.Modalidad == "RECOGER")
                    {
                        TempData["PushAviso"] = "Pase a recoger hasta 1 día máximo después de la reserva.";
                    }

                    return RedirectToAction(nameof(ReservaConfirmada), new
                    {
                        id = alquiler.IdAlquiler,
                        idDetalle = detalle.IdDetalle,
                        modalidad = model.Modalidad
                    });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }

            var objetosBucket = await _storage.ListarObjetosAsync();
            ViewData["FotoRuta"] = _storage.ObtenerRutaImagen(_storage.ResolverNombreObjeto(vestido, objetosBucket));
            ViewData["Vestido"] = vestido;
            return View(model);
        }

        // GET: Vestido/ReservaConfirmada/5
        [Authorize(Roles = "Cliente,Admin,Empleado")]
        [HttpGet]
        public async Task<IActionResult> ReservaConfirmada(int id, int idDetalle, string modalidad = "RECOGER")
        {
            var alquiler = await _context.Alquiler
                .Include(a => a.Cliente)
                .FirstOrDefaultAsync(a => a.IdAlquiler == id);

            var detalle = await _context.DetalleAlquiler
                .Include(d => d.Vestido)
                .FirstOrDefaultAsync(d => d.IdDetalle == idDetalle && d.IdAlquiler == id);

            if (alquiler == null || detalle == null)
            {
                return NotFound();
            }

            if (User.IsInRole("Cliente") &&
                int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idCli) &&
                alquiler.IdCliente != idCli)
            {
                return Forbid();
            }

            ViewData["Alquiler"] = alquiler;
            ViewData["Detalle"] = detalle;
            ViewData["Modalidad"] = modalidad;
            return View();
        }
    }

    public class ReservarVestidoViewModel
    {
        public int IdVestido { get; set; }

        [Required(ErrorMessage = "La fecha de inicio es obligatoria.")]
        [Display(Name = "Fecha de inicio")]
        public DateOnly FechaInicio { get; set; }

        [Required(ErrorMessage = "La fecha de devolución es obligatoria.")]
        [Display(Name = "Fecha de devolución")]
        public DateOnly FechaFin { get; set; }

        [Required]
        [Display(Name = "Modalidad de entrega")]
        public string Modalidad { get; set; } = "RECOGER";

        [StringLength(150)]
        [Display(Name = "Dirección de entrega")]
        public string? DireccionEntrega { get; set; }

        [StringLength(200)]
        [Display(Name = "Notas adicionales (opcional)")]
        public string? Notas { get; set; }
    }
}
