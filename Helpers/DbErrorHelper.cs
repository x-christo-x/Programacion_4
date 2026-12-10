using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace TiendaVestidos.Helpers
{
    public static class DbErrorHelper
    {
        public static string ObtenerMensajeAmigable(Exception ex)
        {
            var pgEx = BuscarPostgresException(ex);
            if (pgEx != null)
            {
                return pgEx.SqlState switch
                {
                    "23505" => "Ya existe un registro con ese dato único (CI, código, nombre o referencia duplicada).",
                    "23503" => "No se puede completar la operación porque el registro está relacionado con otros datos o hace referencia a un elemento que no existe.",
                    "23514" => "Uno de los valores ingresados no cumple con las reglas permitidas (verifica montos positivos, fechas válidas o estados permitidos).",
                    "23502" => "Falta completar un campo obligatorio.",
                    "22001" => "Uno de los textos ingresados supera el largo máximo permitido.",
                    _ => $"Error en la base de datos ({pgEx.SqlState}): {pgEx.MessageText}"
                };
            }

            if (ex is NpgsqlException || ex.InnerException is NpgsqlException)
            {
                return "No se pudo comunicar con PostgreSQL. Verifica que el servidor de base de datos esté encendido y accesible.";
            }

            if (ex is DbUpdateConcurrencyException)
            {
                return "El registro fue modificado o eliminado por otro proceso. Recarga la página e intenta nuevamente.";
            }

            return "Ocurrió un error inesperado al procesar la solicitud. Revisa los datos e intenta nuevamente.";
        }

        private static PostgresException? BuscarPostgresException(Exception? ex)
        {
            while (ex != null)
            {
                if (ex is PostgresException pgEx)
                {
                    return pgEx;
                }
                ex = ex.InnerException;
            }
            return null;
        }
    }
}
