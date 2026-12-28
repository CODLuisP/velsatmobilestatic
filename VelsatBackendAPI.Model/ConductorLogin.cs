using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace VelsatBackendAPI.Model
{
    // Login del conductor por DNI (taxi.dni) y clave.
    public class ConductorLoginRequest
    {
        public string? Dni { get; set; }
        public string? Clave { get; set; }
    }

    // Sesión guardada en el celular (huella o PIN) que se quiere volver a usar.
    public class SesionConductorRequest
    {
        public string? Token { get; set; }   // el que devolvió el login; puede estar vencido
        public string? Codigo { get; set; }  // taxi.codtaxi
    }

    // Ficha del conductor tal como sale de la tabla taxi.
    public class FichaConductor
    {
        public string? Codigo { get; set; }   // taxi.codtaxi
        public string? Usuario { get; set; }  // taxi.login (se sigue guardando para las apps antiguas)
        public string? Nombre { get; set; }
        public string? Brevete { get; set; }
        public string? Dni { get; set; }
        public string? Modulos { get; set; }  // taxi.modulos: texto JSON, p. ej. ["conductor","turismo"]
        public string? Empresa { get; set; }  // taxi.codusuario
    }

    // Nombre con el que la empresa muestra un servicio (tabla servicio_empresa).
    public class ServicioEtiqueta
    {
        public string? Modulo { get; set; }
        public string? Etiqueta { get; set; }
    }

    // Servicios que puede ver un conductor con DNI en la app. "transmision" no va aquí: esos usuarios
    // son equipos que solo comparten ubicación y siguen entrando por usuario (servermobile).
    // Servicios que puede ver un conductor en la app. Se guardan por clave (palabra), no por letra.
    public static class ModulosConductor
    {
        public static readonly string[] Todos =
        {
            TipoUsuario.Conductor, TipoUsuario.Turismo, TipoUsuario.Rutas
        };

        /// <summary>Lee taxi.modulos. Ignora claves desconocidas y repetidas; si el texto no es válido, devuelve vacío.</summary>
        public static List<string> Parsear(string? json)
        {
            var resultado = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return resultado;

            try
            {
                var claves = JsonSerializer.Deserialize<List<string>>(json);
                if (claves == null) return resultado;

                foreach (var clave in claves)
                {
                    var modulo = TipoUsuario.Normalizar(clave ?? string.Empty);
                    if (Todos.Contains(modulo) && !resultado.Contains(modulo)) resultado.Add(modulo);
                }
            }
            catch (JsonException)
            {
            }

            return resultado;
        }

        public static string EtiquetaPredeterminada(string modulo)
        {
            return modulo switch
            {
                TipoUsuario.Conductor => "Servicios",
                TipoUsuario.Turismo => "Turismo",
                TipoUsuario.Rutas => "Rutas",
                _ => modulo
            };
        }

        /// <summary>El DNI tiene 8 dígitos; 9 si es un documento de extranjería.</summary>
        public static bool DniValido(string? dni)
        {
            return dni != null && (dni.Length == 8 || dni.Length == 9) && dni.All(c => c >= '0' && c <= '9');
        }
    }
}
