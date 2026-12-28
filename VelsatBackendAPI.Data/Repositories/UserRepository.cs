using Dapper;
using System;
using System.Data;
using System.Threading.Tasks;
using VelsatBackendAPI.Model;

namespace VelsatBackendAPI.Data.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly IDbConnection _defaultConnection;
        private readonly IDbTransaction _defaultTransaction;

        public UserRepository(IDbConnection defaultConnection, IDbTransaction defaultTransaction)
        {
            _defaultConnection = defaultConnection;
            _defaultTransaction = defaultTransaction;
        }

        public async Task<Account> GetDetails(string accountID, string tipo)
        {
            tipo = TipoUsuario.Normalizar(tipo);
            string sql = tipo switch
            {
                TipoUsuario.Cliente => @"
                    SELECT description, ruc, contactEmail, contactPhone 
                    FROM usuarios 
                    WHERE accountID = @AccountID",

                TipoUsuario.Pasajero => @"
                    SELECT apellidos, dni, telefono, codlan, empresa 
                    FROM cliente 
                    WHERE codlan = @AccountID",

                TipoUsuario.Conductor or TipoUsuario.Transmision or TipoUsuario.Turismo => @"
                    SELECT apellidos, nombres, dni, telefono, login
                    FROM taxi
                    WHERE login = @AccountID",

                _ => throw new ArgumentException("Tipo de usuario no válido", nameof(tipo))
            };

            return await _defaultConnection.QueryFirstOrDefaultAsync<Account>(
                sql,
                new { AccountID = accountID },
                transaction: _defaultTransaction); // ✅ Agregar transaction
        }

        public async Task<bool> UpdateUser(Account account, string tipo)
        {
            tipo = TipoUsuario.Normalizar(tipo);
            string sql = tipo switch
            {
                TipoUsuario.Cliente => @"
                    UPDATE usuarios 
                    SET description = @Description, contactEmail = @ContactEmail, 
                        contactPhone = @ContactPhone 
                    WHERE accountID = @AccountID",

                TipoUsuario.Pasajero => @"
                    UPDATE cliente 
                    SET apellidos = @Apellidos, codlan = @Codlan, telefono = @Telefono 
                    WHERE codlan = @AccountID",

                TipoUsuario.Conductor or TipoUsuario.Turismo => @"
                    UPDATE taxi
                    SET apellidos = @Apellidos, login = @Login, telefono = @Telefono, nombres = NULL
                    WHERE login = @AccountID",

                _ => throw new ArgumentException("Tipo de usuario no válido", nameof(tipo))
            };

            var parameters = new
            {
                Description = account.Description,
                ContactEmail = account.ContactEmail,
                ContactPhone = account.ContactPhone,
                Apellidos = account.Apellidos,
                Codlan = account.Codlan,
                Telefono = account.Telefono,
                Login = account.Login,
                AccountID = account.AccountID
            };

            var rowsAffected = await _defaultConnection.ExecuteAsync(
                sql,
                parameters,
                transaction: _defaultTransaction); // ✅ Agregar transaction

            // ❌ NO hacer commit aquí - lo hace el controlador
            return rowsAffected > 0;
        }

        public async Task<bool> UpdatePassword(string username, string password, string tipo)
        {
            tipo = TipoUsuario.Normalizar(tipo);
            string sql = tipo switch
            {
                TipoUsuario.Cliente => @"UPDATE usuarios SET password = @Password WHERE accountID = @AccountID",
                TipoUsuario.Pasajero => @"UPDATE cliente SET clave = @Clave WHERE codlan = @AccountID",
                TipoUsuario.Conductor or TipoUsuario.Turismo => @"UPDATE taxi SET clave = @Clave WHERE login = @AccountID",
                _ => throw new ArgumentException("Tipo de usuario no válido", nameof(tipo))
            };

            var parameters = new
            {
                AccountID = username,
                Password = password,
                Clave = password
            };

            var rowsAffected = await _defaultConnection.ExecuteAsync(
                sql,
                parameters,
                transaction: _defaultTransaction); // ✅ Agregar transaction

            // ❌ NO hacer commit aquí - lo hace el controlador
            return rowsAffected > 0;
        }

        // Tipos: cliente (usuarios), conductor y transmision (taxi), turismo (taxi, turismo = '1'),
        //        rutas (taxi), pasajero y pasajeroruta (cliente). Acepta también las letras antiguas.
        public async Task<Account> ValidateUser(string login, string clave, string tipo)
        {
            tipo = TipoUsuario.Normalizar(tipo);
            string sql = tipo switch
            {
                TipoUsuario.Cliente => @"
                    SELECT accountID, password, description
                    FROM usuarios
                    WHERE accountID = @Login AND password = @Clave",

                TipoUsuario.Pasajero or TipoUsuario.PasajeroRuta => @"
                    SELECT codcliente AS Codigo, codlan AS AccountID, clave AS Password, 
                           apellidos AS Description 
                    FROM cliente 
                    WHERE codlan = @Login AND clave = @Clave AND estadocuenta = 'A'",

                TipoUsuario.Conductor or TipoUsuario.Transmision => @"
                    SELECT codtaxi AS Codigo, login AS AccountID, clave AS Password,
                           CONCAT(apellidos, ' ', nombres) AS Description
                    FROM taxi
                    WHERE login = @Login AND clave = @Clave AND estado = 'A'",

                // Conductor de rutas: igual que C/R pero devuelve el brevete.
                TipoUsuario.Rutas => @"
                    SELECT codtaxi AS Codigo, login AS AccountID, clave AS Password,
                           CONCAT(apellidos, ' ', nombres) AS Description, brevete AS Brevete
                    FROM taxi
                    WHERE login = @Login AND clave = @Clave AND estado = 'A'",

                // Conductor de turismo: se filtra por turismo = '1' en vez de estado = 'A', ya que los
                // conductores creados desde ServTurismo no completan la columna "estado".
                // CONCAT_WS evita que el resultado quede NULL cuando "nombres" no fue cargado.
                TipoUsuario.Turismo => @"
                    SELECT codtaxi AS Codigo, login AS AccountID, clave AS Password,
                           CONCAT_WS(' ', apellidos, nombres) AS Description, brevete AS Brevete
                    FROM taxi
                    WHERE login = @Login AND clave = @Clave AND turismo = '1'",

                _ => throw new ArgumentException("Tipo de usuario no válido", nameof(tipo))
            };

            return await _defaultConnection.QueryFirstOrDefaultAsync<Account>(
                sql,
                new { Login = login, Clave = clave },
                transaction: _defaultTransaction); // ✅ Agregar transaction
        }

        // Conductor activo: estado = 'A', o turismo = '1' (los de turismo creados desde ServTurismo
        // no completan "estado").
        public async Task<IEnumerable<FichaConductor>> BuscarConductorPorDni(string dni, string clave)
        {
            const string sql = @"
                SELECT codtaxi AS Codigo, login AS Usuario,
                       CONCAT_WS(' ', apellidos, nombres) AS Nombre,
                       brevete AS Brevete, TRIM(dni) AS Dni, modulos AS Modulos, codusuario AS Empresa
                FROM taxi
                WHERE TRIM(dni) = @Dni AND clave = @Clave
                  AND (estado = 'A' OR turismo = '1')";

            return await _defaultConnection.QueryAsync<FichaConductor>(
                sql,
                new { Dni = dni, Clave = clave },
                transaction: _defaultTransaction);
        }

        // Ficha activa de una sesión guardada en el celular. No devuelve nada si la ficha se desactivó
        // o si su usuario cambió. Compara también con el DNI porque las fichas sin login lo usan como usuario.
        public async Task<IEnumerable<FichaConductor>> BuscarConductorDeSesion(string usuario, string? codigo)
        {
            const string sql = @"
                SELECT codtaxi AS Codigo, login AS Usuario,
                       CONCAT_WS(' ', apellidos, nombres) AS Nombre,
                       brevete AS Brevete, TRIM(dni) AS Dni, modulos AS Modulos, codusuario AS Empresa
                FROM taxi
                WHERE (login = @Usuario OR TRIM(dni) = @Usuario)
                  AND (@Codigo IS NULL OR codtaxi = @Codigo)
                  AND (estado = 'A' OR turismo = '1')";

            return await _defaultConnection.QueryAsync<FichaConductor>(
                sql,
                new { Usuario = usuario, Codigo = string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim() },
                transaction: _defaultTransaction);
        }

        // Si la tabla servicio_empresa aún no existe o falla la consulta, el login sigue con los nombres estándar.
        public async Task<IEnumerable<ServicioEtiqueta>> GetServiciosEmpresa(string empresa)
        {
            try
            {
                return await _defaultConnection.QueryAsync<ServicioEtiqueta>(
                    "SELECT modulo AS Modulo, etiqueta AS Etiqueta FROM servicio_empresa WHERE codusuario = @Empresa AND activo = 1",
                    new { Empresa = empresa },
                    transaction: _defaultTransaction);
            }
            catch (Exception)
            {
                return Enumerable.Empty<ServicioEtiqueta>();
            }
        }
    }
}