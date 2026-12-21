namespace VelsatBackendAPI.Model
{
    // Tipos de usuario de la app móvil.
    // En servermobile.tipo y en las APIs nuevas se usa la palabra. Las letras antiguas
    // (n, c, p, t, u, r, m) se siguen aceptando para las apps que ya están instaladas.
    public static class TipoUsuario
    {
        public const string Cliente = "cliente";           // antes N: usuario de la plataforma (tabla usuarios)
        public const string Conductor = "conductor";       // antes C: conductor de servicios (tabla taxi)
        public const string Turismo = "turismo";           // antes T: conductor de turismo (tabla taxi)
        public const string Rutas = "rutas";               // antes U: conductor de rutas (tabla taxi)
        public const string Transmision = "transmision";   // antes R: transmisión GPS desde el celular (tabla taxi)
        public const string Pasajero = "pasajero";         // antes P: pasajero de servicios (tabla cliente)
        public const string PasajeroRuta = "pasajeroruta"; // antes M: pasajero de rutas (tabla cliente)

        /// <summary>Devuelve la palabra del tipo (acepta la letra antigua o la palabra); vacío si no es válido.</summary>
        public static string Normalizar(string tipo)
        {
            switch (tipo == null ? "" : tipo.Trim().ToLowerInvariant())
            {
                case "n": case Cliente: return Cliente;
                case "c": case Conductor: return Conductor;
                case "t": case Turismo: return Turismo;
                case "u": case Rutas: return Rutas;
                case "r": case Transmision: return Transmision;
                case "p": case Pasajero: return Pasajero;
                case "m": case PasajeroRuta: return PasajeroRuta;
                default: return string.Empty;
            }
        }

        /// <summary>Letra antigua equivalente, para las apps instaladas que todavía la esperan.</summary>
        public static string Letra(string tipo)
        {
            switch (Normalizar(tipo))
            {
                case Cliente: return "n";
                case Conductor: return "c";
                case Turismo: return "t";
                case Rutas: return "u";
                case Transmision: return "r";
                case Pasajero: return "p";
                case PasajeroRuta: return "m";
                default: return string.Empty;
            }
        }
    }
}
