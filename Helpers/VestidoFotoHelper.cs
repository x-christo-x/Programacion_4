using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace TiendaVestidos.Helpers
{
    public static class VestidoFotoHelper
    {
        private static string? _supabaseUrl;
        private static string? _anonKey;
        private const string Bucket = "vestidos";

        private static readonly HashSet<string> ExtensionesPermitidas =
            new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

        private static readonly HttpClient Http = new();

        public static void Configure(string supabaseUrl, string anonKey)
        {
            _supabaseUrl = supabaseUrl?.TrimEnd('/');
            _anonKey = anonKey;
        }

        /// <summary>
        /// Construye el nombre de objeto en Supabase Storage conservando la extensión real del archivo.
        /// </summary>
        public static string ConstruirNombreObjeto(int idVestido, string extension)
        {
            var ext = extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
            return $"{idVestido}{ext}";
        }

        /// <summary>
        /// Extrae el nombre del objeto dentro del bucket a partir de la URL pública almacenada en BD.
        /// </summary>
        public static string? ObtenerNombreObjetoDesdeUrl(string? fotoUrl)
        {
            if (string.IsNullOrWhiteSpace(fotoUrl)) return null;

            var sinQuery = fotoUrl.Split('?', 2)[0];
            var marcador = $"/storage/v1/object/public/{Bucket}/";
            var idx = sinQuery.IndexOf(marcador, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;

            var nombre = sinQuery[(idx + marcador.Length)..].TrimStart('/');
            return string.IsNullOrWhiteSpace(nombre) ? null : nombre;
        }

        /// <summary>
        /// Sube la foto al bucket de Supabase Storage y devuelve la URL pública si la subida fue exitosa.
        /// </summary>
        public static async Task<string?> GuardarFotoAsync(int idVestido, IFormFile? archivo)
        {
            if (archivo == null || archivo.Length == 0) return null;
            if (string.IsNullOrEmpty(_supabaseUrl) || string.IsNullOrEmpty(_anonKey)) return null;

            var ext = Path.GetExtension(archivo.FileName);
            if (string.IsNullOrEmpty(ext) || !ExtensionesPermitidas.Contains(ext)) return null;
            if (archivo.Length > 5 * 1024 * 1024) return null;

            var nombreObjeto = ConstruirNombreObjeto(idVestido, ext);
            var urlSubida = $"{_supabaseUrl}/storage/v1/object/{Bucket}/{nombreObjeto}";

            using var request = new HttpRequestMessage(HttpMethod.Post, urlSubida);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _anonKey);
            request.Headers.Add("apikey", _anonKey);
            request.Headers.Add("x-upsert", "true");

            using var stream = archivo.OpenReadStream();
            request.Content = new StreamContent(stream);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(archivo.ContentType) ? "application/octet-stream" : archivo.ContentType);

            try
            {
                var resp = await Http.SendAsync(request);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    Console.WriteLine($"[Supabase] Error subiendo foto {idVestido}: {(int)resp.StatusCode} {body}");
                    return null;
                }

                var version = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                return $"{_supabaseUrl}/storage/v1/object/public/{Bucket}/{nombreObjeto}?v={version}";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase] Excepción subiendo foto {idVestido}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Elimina del bucket de Supabase Storage el objeto correspondiente a la URL almacenada.
        /// </summary>
        public static async Task EliminarFotoAsync(string? fotoUrl)
        {
            if (string.IsNullOrEmpty(_supabaseUrl) || string.IsNullOrEmpty(_anonKey)) return;

            var nombreObjeto = ObtenerNombreObjetoDesdeUrl(fotoUrl);
            if (string.IsNullOrEmpty(nombreObjeto)) return;

            try
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Delete,
                    $"{_supabaseUrl}/storage/v1/object/{Bucket}/{nombreObjeto}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _anonKey);
                request.Headers.Add("apikey", _anonKey);

                var resp = await Http.SendAsync(request);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    Console.WriteLine($"[Supabase] Error eliminando foto '{nombreObjeto}': {(int)resp.StatusCode} {body}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Supabase] Excepción eliminando foto '{nombreObjeto}': {ex.Message}");
            }
        }

        public static (bool Ok, string? Error) ValidarFoto(IFormFile? archivo)
        {
            if (archivo == null || archivo.Length == 0) return (true, null);
            if (archivo.Length > 5 * 1024 * 1024) return (false, "Máximo 5 MB");

            var ext = Path.GetExtension(archivo.FileName);
            if (!ExtensionesPermitidas.Contains(ext))
                return (false, "Formatos: JPG, PNG, WEBP, GIF");

            return (true, null);
        }
    }
}
