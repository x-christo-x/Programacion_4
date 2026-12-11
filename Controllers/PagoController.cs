using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    [Authorize(Roles = "Admin,Empleado")]
    public class PagoController : Controller
    {
        private readonly TiendaVestidosContext _context;

        public PagoController(TiendaVestidosContext context)
        {
            _context = context;
        }

        private void CargarCombos(Pago? pago = null)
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

            ViewData["IdAlquiler"] = new SelectList(alquileres, "IdAlquiler", "Descripcion", pago?.IdAlquiler);
            ViewData["MetodoPago"] = new SelectList(new[] { "EFECTIVO", "QR", "TRANSFERENCIA", "TARJETA" }, pago?.MetodoPago ?? "EFECTIVO");
            ViewData["Concepto"] = new SelectList(new[] { "ANTICIPO", "ALQUILER", "GARANTIA", "MULTA", "DEVOLUCION_GARANTIA" }, pago?.Concepto ?? "ALQUILER");
        }

        // GET: Pago/ResumenAlquiler/5
        [HttpGet]
        public async Task<IActionResult> ResumenAlquiler(int idAlquiler, int? excluirIdPago = null)
        {
            var resumen = await AlquilerFinanzasHelper.CalcularResumenAsync(_context, idAlquiler, excluirIdPago);
            if (resumen == null)
            {
                return NotFound();
            }

            return Json(resumen);
        }

        // GET: Pago
        public async Task<IActionResult> Index()
        {
            var context = _context.Pago
                .Include(p => p.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .OrderByDescending(p => p.FechaPago);
            return View(await context.ToListAsync());
        }

        // GET: Pago/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pago = await _context.Pago
                .Include(p => p.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .FirstOrDefaultAsync(m => m.IdPago == id);
            if (pago == null)
            {
                return NotFound();
            }

            return View(pago);
        }

        // GET: Pago/Create
        public IActionResult Create(int? idAlquiler = null, string? concepto = null, bool volverAlquiler = false)
        {
            var modelo = new Pago
            {
                IdAlquiler = idAlquiler ?? 0,
                FechaPago = DateTime.Now,
                MetodoPago = "EFECTIVO",
                Concepto = string.IsNullOrWhiteSpace(concepto) ? "ALQUILER" : concepto
            };
            CargarCombos(modelo);
            ViewData["VolverAlquiler"] = volverAlquiler;
            return View(modelo);
        }

        private async Task ValidarLimitePagoAsync(Pago pago, int? excluirIdPago = null)
        {
            if (pago.Monto <= 0)
            {
                ModelState.AddModelError(nameof(pago.Monto), "El monto debe ser mayor a 0.");
                return;
            }

            var resumen = await AlquilerFinanzasHelper.CalcularResumenAsync(_context, pago.IdAlquiler, excluirIdPago);
            if (resumen == null)
            {
                ModelState.AddModelError(nameof(pago.IdAlquiler), "El alquiler seleccionado no existe.");
                return;
            }

            if (pago.Concepto == "DEVOLUCION_GARANTIA")
            {
                if (pago.Monto > resumen.GarantiaDisponibleParaDevolver)
                {
                    ModelState.AddModelError(nameof(pago.Monto),
                        $"No puedes devolver más garantía de la disponible. Límite máximo considerando multas y devoluciones previas: Bs {resumen.GarantiaDisponibleParaDevolver:N2}.");
                }
            }
            else
            {
                if (resumen.TotalACobrar == 0)
                {
                    ModelState.AddModelError(nameof(pago.Monto),
                        "Este alquiler aún no tiene vestidos activos o un monto por cobrar registrado.");
                }
                else if (pago.Monto > resumen.SaldoPendiente)
                {
                    ModelState.AddModelError(nameof(pago.Monto),
                        $"El monto excede el saldo pendiente del cliente. Límite máximo a pagar (alquiler + garantía + multas - pagado): Bs {resumen.SaldoPendiente:N2}.");
                }
            }
        }

        // POST: Pago/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("IdPago,IdAlquiler,FechaPago,Monto,MetodoPago,Concepto,Referencia")] Pago pago,
            bool volverAlquiler = false)
        {
            await ValidarLimitePagoAsync(pago);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(pago);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Pago registrado correctamente.";
                    if (volverAlquiler)
                    {
                        return RedirectToAction("Details", "Alquiler", new { id = pago.IdAlquiler });
                    }
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            ViewData["VolverAlquiler"] = volverAlquiler;
            CargarCombos(pago);
            return View(pago);
        }

        // GET: Pago/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pago = await _context.Pago.FirstOrDefaultAsync(m => m.IdPago == id);
            if (pago == null)
            {
                return NotFound();
            }
            CargarCombos(pago);
            return View(pago);
        }

        // POST: Pago/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IdPago,IdAlquiler,FechaPago,Monto,MetodoPago,Concepto,Referencia")] Pago pago)
        {
            if (id != pago.IdPago)
            {
                return NotFound();
            }

            await ValidarLimitePagoAsync(pago, pago.IdPago);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(pago);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Pago actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    if (!PagoExists(pago.IdPago))
                    {
                        return NotFound();
                    }
                    ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                }
            }
            CargarCombos(pago);
            return View(pago);
        }

        // GET: Pago/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pago = await _context.Pago
                .Include(p => p.Alquiler)
                .ThenInclude(a => a!.Cliente)
                .FirstOrDefaultAsync(m => m.IdPago == id);
            if (pago == null)
            {
                return NotFound();
            }

            return View(pago);
        }

        // POST: Pago/Delete/5
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var pago = await _context.Pago.FindAsync(id);
            if (pago != null)
            {
                try
                {
                    _context.Pago.Remove(pago);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Pago eliminado correctamente.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = DbErrorHelper.ObtenerMensajeAmigable(ex);
                }
            }
            return RedirectToAction(nameof(Index));
        }

        private bool PagoExists(int id)
        {
            return _context.Pago.Any(e => e.IdPago == id);
        }
    }
}
