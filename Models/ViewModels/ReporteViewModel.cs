namespace TiendaVestidos.Models.ViewModels
{
    public class ReporteConceptoItem
    {
        public string Concepto { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal Total { get; set; }
    }

    public class ReporteMetodoPagoItem
    {
        public string MetodoPago { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal Total { get; set; }
    }

    public class ReporteTopVestidoItem
    {
        public int IdVestido { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? FotoStorage { get; set; }
        public int VecesAlquilado { get; set; }
        public decimal IngresoGenerado { get; set; }
    }

    public class ReporteTopEmpleadoItem
    {
        public int IdEmpleado { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;
        public string? Cargo { get; set; }
        public int TotalAlquileres { get; set; }
        public int TotalVestidos { get; set; }
        public decimal IngresoGenerado { get; set; }
    }

    public class ReporteViewModel
    {
        public DateOnly FechaDesde { get; set; }
        public DateOnly FechaHasta { get; set; }

        // KPIs principales
        public int TotalAlquileres { get; set; }
        public int TotalDetallesAlquiler { get; set; }
        public decimal IngresosBrutosPagos { get; set; }
        public decimal DevolucionesGarantia { get; set; }
        public decimal IngresosNetosPagos => IngresosBrutosPagos - DevolucionesGarantia;
        public decimal TotalMultasRegistradas { get; set; }
        public decimal CostoMantenimientos { get; set; }
        public decimal BalanceOperativo => IngresosNetosPagos - CostoMantenimientos;

        // Desgloses
        public List<ReporteConceptoItem> PagosPorConcepto { get; set; } = new();
        public List<ReporteMetodoPagoItem> PagosPorMetodo { get; set; } = new();
        public List<ReporteTopVestidoItem> TopVestidos { get; set; } = new();
        public List<ReporteTopEmpleadoItem> TopEmpleados { get; set; } = new();

        // Listados detallados
        public List<Pago> Pagos { get; set; } = new();
        public List<Alquiler> Alquileres { get; set; } = new();
        public List<Devolucion> Devoluciones { get; set; } = new();
        public List<Mantenimiento> Mantenimientos { get; set; } = new();
    }
}
