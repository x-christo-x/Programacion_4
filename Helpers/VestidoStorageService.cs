using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Supabase;
using Supabase.Storage;
using TiendaVestidos.Models;
using StorageFileOptions = Supabase.Storage.FileOptions;

namespace TiendaVestidos.Helpers
{
    public class StorageObjetoInfo
    {
        public string Nombre { get; set; } = string.Empty;
        public long? TamanoBytes { get; set; }
        public string? MimeType { get; set; }
        public DateTime? Actualizado { get; set; }
        public string RutaLocal => $"/Vestido/Archivo?nombre={Uri.EscapeDataString(Nombre)}";
    }

    public class StorageOperacionResultado
    {
        public bool Ok { get; set; }
        public string? NombreObjeto { get; set; }
        public string? Error { get; set; }
    }

    public interface IVestidoStorageService
    {
        string BucketName { get; }
        bool EstaConfigurado { get; }
        (bool Ok, string? Error) ValidarArchivo(IFormFile? archivo);
        string? NormalizarNombreObjeto(string? valor);
        string? ObtenerRutaImagen(string? nombreObjeto);
        string? ResolverNombreObjeto(Vestido vestido, IReadOnlyList<StorageObjetoInfo> objetosEnBucket);
        Task<IReadOnlyList<StorageObjetoInfo>> ListarObjetosAsync(bool forzarRecarga = false, CancellationToken ct = default);
        Task<(byte[] Bytes, string ContentType)?> DescargarArchivoAsync(string nombreObjeto, CancellationToken ct = default);
        Task<StorageOperacionResultado> SubirFotoAsync(int idVestido, IFormFile? archivo, CancellationToken ct = default);
        Task<StorageOperacionResultado> EliminarFotoAsync(string? nombreObjeto, CancellationToken ct = default);
        Task<int> SincronizarVestidosAsync(TiendaVestidosContext context, CancellationToken ct = default);
    }

    public class VestidoStorageService : IVestidoStorageService
    {
        private const string CacheListaKey = "storage:vestidos:lista";
        private static readonly TimeSpan CacheListaTtl = TimeSpan.FromSeconds(45);
        private static readonly TimeSpan CacheArchivoTtl = TimeSpan.FromMinutes(10);

        private static readonly HashSet<string> ExtensionesPermitidas =
            new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

        private readonly SupabaseConfig _config;
        private readonly IMemoryCache _cache;
        private readonly Supabase.Client? _client;

        public VestidoStorageService(IOptions<SupabaseConfig> options, IMemoryCache cache)
        {
            _config = options.Value;
            _cache = cache;

            var url = _config.Url?.TrimEnd('/');
            var key = !string.IsNullOrWhiteSpace(_config.ServiceKey)
                ? _config.ServiceKey.Trim()
                : _config.AnonKey?.Trim();

            if (!string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(key))
            {
                _client = new Supabase.Client(url, key, new SupabaseOptions
                {
                    AutoConnectRealtime = false
                });
            }
        }

        public string BucketName => string.IsNullOrWhiteSpace(_config.Bucket) ? "vestidos" : _config.Bucket.Trim();

        public bool EstaConfigurado => _client != null;

        public (bool Ok, string? Error) ValidarArchivo(IFormFile? archivo)
        {
            if (archivo == null || archivo.Length == 0) return (true, null);
            if (archivo.Length > 5 * 1024 * 1024) return (false, "La fotografía no puede superar 5 MB.");

            var ext = Path.GetExtension(archivo.FileName);
            if (string.IsNullOrEmpty(ext) || !ExtensionesPermitidas.Contains(ext))
                return (false, "Formatos permitidos: JPG, PNG, WEBP, GIF.");

            return (true, null);
        }

        public string? NormalizarNombreObjeto(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;

            var limpio = valor.Trim().Split('?', 2)[0];
            var marcador = $"/storage/v1/object/public/{BucketName}/";
            var idx = limpio.IndexOf(marcador, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                limpio = limpio[(idx + marcador.Length)..];
            }

            var marcadorAuth = $"/storage/v1/object/{BucketName}/";
            var idxAuth = limpio.IndexOf(marcadorAuth, StringComparison.OrdinalIgnoreCase);
            if (idxAuth >= 0)
            {
                limpio = limpio[(idxAuth + marcadorAuth.Length)..];
            }

            limpio = limpio.TrimStart('/');
            if (limpio.StartsWith($"{BucketName}/", StringComparison.OrdinalIgnoreCase))
            {
                limpio = limpio[(BucketName.Length + 1)..];
            }

            return string.IsNullOrWhiteSpace(limpio) ? null : limpio;
        }

        public string? ObtenerRutaImagen(string? nombreObjeto)
        {
            var nombre = NormalizarNombreObjeto(nombreObjeto);
            if (string.IsNullOrWhiteSpace(nombre)) return null;
            return $"/Vestido/Archivo?nombre={Uri.EscapeDataString(nombre)}";
        }

        public string? ResolverNombreObjeto(Vestido vestido, IReadOnlyList<StorageObjetoInfo> objetosEnBucket)
        {
            var guardado = NormalizarNombreObjeto(vestido.FotoStorage);
            if (!string.IsNullOrWhiteSpace(guardado))
            {
                return guardado;
            }

            if (objetosEnBucket.Count == 0) return null;

            var idStr = vestido.IdVestido.ToString();
            var codigo = vestido.Codigo?.Trim();

            var match = objetosEnBucket.FirstOrDefault(o =>
            {
                var baseName = Path.GetFileNameWithoutExtension(o.Nombre);
                return string.Equals(baseName, idStr, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(codigo) && string.Equals(baseName, codigo, StringComparison.OrdinalIgnoreCase));
            });

            return match?.Nombre;
        }

        public async Task<IReadOnlyList<StorageObjetoInfo>> ListarObjetosAsync(bool forzarRecarga = false, CancellationToken ct = default)
        {
            if (_client == null) return Array.Empty<StorageObjetoInfo>();

            if (!forzarRecarga && _cache.TryGetValue(CacheListaKey, out IReadOnlyList<StorageObjetoInfo>? cached) && cached != null)
            {
                return cached;
            }

            try
            {
                var files = await _client.Storage
                    .From(BucketName)
                    .ListAsync("", new SearchOptions { Limit = 500, Offset = 0 }, ct);

                var resultado = (files ?? new List<FileObject>())
                    .Where(f => !string.IsNullOrWhiteSpace(f.Name) && !f.IsFolder)
                    .Where(f => ExtensionesPermitidas.Contains(Path.GetExtension(f.Name!)))
                    .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(f => new StorageObjetoInfo
                    {
                        Nombre = f.Name!,
                        TamanoBytes = ObtenerTamano(f),
                        MimeType = ObtenerMimeDesdeMeta(f) ?? ObtenerContentTypePorExtension(f.Name!),
                        Actualizado = f.UpdatedAt ?? f.CreatedAt
                    })
                    .ToList();

                _cache.Set(CacheListaKey, (IReadOnlyList<StorageObjetoInfo>)resultado, CacheListaTtl);
                return resultado;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase Storage] Error listando bucket '{BucketName}': {ex.Message}");
                return Array.Empty<StorageObjetoInfo>();
            }
        }

        public async Task<(byte[] Bytes, string ContentType)?> DescargarArchivoAsync(string nombreObjeto, CancellationToken ct = default)
        {
            var limpio = NormalizarNombreObjeto(nombreObjeto);
            if (string.IsNullOrWhiteSpace(limpio) || _client == null) return null;

            // Prevenir traversal
            if (limpio.Contains("..")) return null;

            var cacheKey = $"storage:vestidos:file:{limpio.ToLowerInvariant()}";
            if (_cache.TryGetValue(cacheKey, out (byte[] Bytes, string ContentType) cached))
            {
                return cached;
            }

            try
            {
                var bucket = _client.Storage.From(BucketName);
                byte[]? bytes = null;

                try
                {
                    bytes = await bucket.DownloadAsync(limpio, null, ct);
                }
                catch
                {
                    bytes = await bucket.DownloadPublicAsync(limpio, null, ct);
                }

                if (bytes == null || bytes.Length == 0) return null;

                var item = (bytes, ObtenerContentTypePorExtension(limpio));
                _cache.Set(cacheKey, item, CacheArchivoTtl);
                return item;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase Storage] Error descargando '{limpio}' del bucket '{BucketName}': {ex.Message}");
                return null;
            }
        }

        public async Task<StorageOperacionResultado> SubirFotoAsync(int idVestido, IFormFile? archivo, CancellationToken ct = default)
        {
            if (archivo == null || archivo.Length == 0)
            {
                return new StorageOperacionResultado { Ok = false, Error = "No se seleccionó ningún archivo." };
            }

            if (_client == null)
            {
                return new StorageOperacionResultado { Ok = false, Error = "Supabase Storage no está configurado." };
            }

            var (valido, errorVal) = ValidarArchivo(archivo);
            if (!valido)
            {
                return new StorageOperacionResultado { Ok = false, Error = errorVal };
            }

            var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
            var nombreObjeto = $"{idVestido}{ext}";
            var contentType = string.IsNullOrWhiteSpace(archivo.ContentType)
                ? ObtenerContentTypePorExtension(nombreObjeto)
                : archivo.ContentType;

            try
            {
                using var ms = new MemoryStream();
                await archivo.CopyToAsync(ms, ct);
                var bytes = ms.ToArray();

                await _client.Storage
                    .From(BucketName)
                    .Upload(bytes, nombreObjeto, new StorageFileOptions
                    {
                        Upsert = true,
                        ContentType = contentType,
                        CacheControl = "3600"
                    }, cancellationToken: ct);

                InvalidarCache(nombreObjeto);
                return new StorageOperacionResultado { Ok = true, NombreObjeto = nombreObjeto };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase Storage] Error subiendo '{nombreObjeto}' a '{BucketName}': {ex.Message}");
                var detalle = TraducirErrorStorage(ex);
                return new StorageOperacionResultado { Ok = false, Error = detalle };
            }
        }

        public async Task<StorageOperacionResultado> EliminarFotoAsync(string? nombreObjeto, CancellationToken ct = default)
        {
            var limpio = NormalizarNombreObjeto(nombreObjeto);
            if (string.IsNullOrWhiteSpace(limpio))
            {
                return new StorageOperacionResultado { Ok = true };
            }

            if (_client == null)
            {
                return new StorageOperacionResultado { Ok = false, Error = "Supabase Storage no está configurado." };
            }

            try
            {
                await _client.Storage
                    .From(BucketName)
                    .RemoveAsync(limpio, ct);

                InvalidarCache(limpio);
                return new StorageOperacionResultado { Ok = true, NombreObjeto = limpio };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase Storage] Error eliminando '{limpio}' de '{BucketName}': {ex.Message}");
                return new StorageOperacionResultado { Ok = false, Error = TraducirErrorStorage(ex) };
            }
        }

        public async Task<int> SincronizarVestidosAsync(TiendaVestidosContext context, CancellationToken ct = default)
        {
            var objetos = await ListarObjetosAsync(forzarRecarga: true, ct);
            var vestidos = await context.Vestido.ToListAsync(ct);
            var actualizados = 0;

            foreach (var v in vestidos)
            {
                var normalizado = NormalizarNombreObjeto(v.FotoStorage);
                if (!string.IsNullOrWhiteSpace(normalizado) && normalizado != v.FotoStorage)
                {
                    v.FotoStorage = normalizado;
                    actualizados++;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(v.FotoStorage))
                {
                    var match = ResolverNombreObjeto(v, objetos);
                    if (!string.IsNullOrWhiteSpace(match))
                    {
                        v.FotoStorage = match;
                        actualizados++;
                    }
                }
            }

            if (actualizados > 0)
            {
                await context.SaveChangesAsync(ct);
            }

            return actualizados;
        }

        private void InvalidarCache(string? nombreObjeto)
        {
            _cache.Remove(CacheListaKey);
            if (!string.IsNullOrWhiteSpace(nombreObjeto))
            {
                _cache.Remove($"storage:vestidos:file:{nombreObjeto.ToLowerInvariant()}");
            }
        }

        private static long? ObtenerTamano(FileObject f)
        {
            if (f.MetaData != null && f.MetaData.TryGetValue("size", out var raw) && raw != null)
            {
                if (long.TryParse(raw.ToString(), out var size)) return size;
            }
            return null;
        }

        private static string? ObtenerMimeDesdeMeta(FileObject f)
        {
            if (f.MetaData != null && f.MetaData.TryGetValue("mimetype", out var raw))
            {
                return raw?.ToString();
            }
            return null;
        }

        private static string ObtenerContentTypePorExtension(string nombre)
        {
            return Path.GetExtension(nombre).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "application/octet-stream"
            };
        }

        private string TraducirErrorStorage(Exception ex)
        {
            var msg = ex.Message ?? string.Empty;
            if (msg.Contains("401", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("403", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("row-level security", StringComparison.OrdinalIgnoreCase))
            {
                return $"Supabase Storage rechazó la operación en el bucket '{BucketName}' por permisos RLS (401/403). Configura 'Supabase:ServiceKey' o habilita políticas de escritura/borrado para el bucket '{BucketName}'.";
            }
            return $"Error en Supabase Storage ({BucketName}): {msg}";
        }
    }
}
