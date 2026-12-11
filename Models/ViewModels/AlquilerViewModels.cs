using TiendaVestidos.Helpers;

namespace TiendaVestidos.Models.ViewModels
{
    public class AlquilerListaItemViewModel
    {
        public Alquiler Alquiler { get; set; } = new();
        public int CantidadVestidos { get; set; }
        public ResumenFinancieroAlquiler Finanzas { get; set; } = new();
    }

    public class AlquilerDetalleCompletoViewModel
    {
        public Alquiler Alquiler { get; set; } = new();
        public List<DetalleAlquiler> Detalles { get; set; } = new();
        public List<Pago> Pagos { get; set; } = new();
        public List<Devolucion> Devoluciones { get; set; } = new();
        public Dictionary<int, string?> FotosPorVestido { get; set; } = new();
        public ResumenFinancieroAlquiler Finanzas { get; set; } = new();
        public string CodigoBarrasSvg { get; set; } = string.Empty;
        public string CodigoQrSvg { get; set; } = string.Empty;
    }
}
