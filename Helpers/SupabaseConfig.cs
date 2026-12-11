namespace TiendaVestidos.Helpers
{
    public class SupabaseConfig
    {
        public string Url { get; set; } = string.Empty;
        public string AnonKey { get; set; } = string.Empty;
        public string? ServiceKey { get; set; }
        public string Bucket { get; set; } = "vestidos";
    }
}
