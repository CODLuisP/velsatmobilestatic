using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using VelsatBackendAPI.Data.Repositories;
using VelsatBackendAPI.Model;
using VelsatBackendAPI.Services;
using VelsatMobile.Data.Repositories;

namespace VelsatBackendAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LoginController : ControllerBase
    {
        private readonly IReadOnlyUnitOfWork _readOnlyUow;
        private readonly string secretkey;
        private readonly LimitadorIntentos _limitador;

        public LoginController(IReadOnlyUnitOfWork readOnlyUow, IConfiguration config, LimitadorIntentos limitador)
        {
            _readOnlyUow = readOnlyUow;
            _limitador = limitador;
            secretkey = config.GetSection("settings").GetSection("secretkey").Value;
        }

        [HttpPost("MobileLogin")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Login) || string.IsNullOrEmpty(request.Clave))
            {
                return BadRequest("Los campos están vacíos");
            }

            // Tipos: cliente (tabla usuarios), conductor, turismo, rutas y transmision (tabla taxi),
            // pasajero y pasajeroruta (tabla cliente). También se aceptan las letras antiguas.
            var tipo = TipoUsuario.Normalizar(request.Tipo);
            if (tipo == string.Empty)
            {
                return BadRequest("Tipo de usuario no válido");
            }

            var account = await _readOnlyUow.UserRepository.ValidateUser(request.Login, request.Clave, tipo);

            if (account != null)
            {
                var token = GenerateLoginToken(account);

                return StatusCode(StatusCodes.Status200OK, new
                {
                    Token = token,
                    Username = request.Login,
                    Account = new
                    {
                        AccountID = account.AccountID,
                        Description = account.Description,
                        Codigo = account.Codigo,
                        Brevete = account.Brevete,
                    }
                });
            }

            return StatusCode(StatusCodes.Status401Unauthorized);
        }

        // Login del conductor con DNI y clave. Devuelve los servicios (modulos) que puede ver:
        // la app muestra un selector si son varios, o entra directo si es uno.
        //   400 datos inválidos | 401 DNI o clave incorrectos | 403 sin servicios asignados
        //   409 DNI en más de una ficha | 429 demasiados intentos (5 fallos en 15 minutos por DNI)
        [HttpPost("MobileLoginConductor")]
        public async Task<IActionResult> LoginConductor([FromBody] ConductorLoginRequest request)
        {
            var dni = request?.Dni?.Trim();
            var clave = request?.Clave;

            if (!ModulosConductor.DniValido(dni) || string.IsNullOrEmpty(clave))
            {
                return BadRequest(new { message = "Ingresa tu DNI de 8 dígitos y tu contraseña" });
            }

            var espera = _limitador.TiempoDeBloqueo(dni!);
            if (espera.HasValue)
            {
                var segundos = (int)Math.Ceiling(espera.Value.TotalSeconds);
                Response.Headers["Retry-After"] = segundos.ToString();
                return StatusCode(StatusCodes.Status429TooManyRequests, new
                {
                    message = "Demasiados intentos. Vuelve a intentarlo en unos minutos.",
                    retryAfterSeconds = segundos
                });
            }

            var fichas = (await _readOnlyUow.UserRepository.BuscarConductorPorDni(dni!, clave)).ToList();

            if (fichas.Count == 0)
            {
                _limitador.RegistrarFallo(dni!);
                return StatusCode(StatusCodes.Status401Unauthorized);
            }

            if (fichas.Count > 1)
            {
                return Conflict(new { message = "Tu DNI está duplicado. Comunícate con tu empresa." });
            }

            var ficha = fichas[0];
            var modulos = ModulosConductor.Parsear(ficha.Modulos);

            if (modulos.Count == 0)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Aún no tienes tipos de servicio asignados." });
            }

            _limitador.Reiniciar(dni!);

            // Nombre de cada servicio según la empresa; si no definió el suyo, el estándar.
            var etiquetas = (await _readOnlyUow.UserRepository.GetServiciosEmpresa(ficha.Empresa ?? string.Empty))
                .Where(e => !string.IsNullOrWhiteSpace(e.Modulo) && !string.IsNullOrWhiteSpace(e.Etiqueta))
                .ToDictionary(e => e.Modulo!, e => e.Etiqueta!, StringComparer.OrdinalIgnoreCase);

            var usuario = string.IsNullOrWhiteSpace(ficha.Usuario) ? dni! : ficha.Usuario!;

            return Ok(new
            {
                Token = GenerateLoginToken(new Account { AccountID = usuario }),
                Username = usuario,
                Account = new
                {
                    AccountID = usuario,
                    Description = ficha.Nombre,
                    Codigo = ficha.Codigo,
                    Brevete = ficha.Brevete,
                    Dni = ficha.Dni,
                },
                Modulos = modulos,
                Servicios = modulos.Select(m => new
                {
                    Modulo = m,
                    Etiqueta = etiquetas.TryGetValue(m, out var etiqueta) ? etiqueta : ModulosConductor.EtiquetaPredeterminada(m)
                }),
            });
        }

        // ← ELIMINAR TODO ESTE BLOQUE:
        // - IniciarTemporizadorDatosEnTiempoReal()
        // - EnviarDatosEnTiempoReal()
        // - ObtenerDatosCargaDesdeBD()
        // - DetenerTimer()

        private string GenerateLoginToken(Account account)
        {
            var keyBytes = Encoding.ASCII.GetBytes(secretkey);

            var claims = new ClaimsIdentity();
            claims.AddClaim(new Claim(ClaimTypes.NameIdentifier, account.AccountID));

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = claims,
                Expires = DateTime.UtcNow.AddHours(4),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256Signature)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var tokenConfig = tokenHandler.CreateToken(tokenDescriptor);

            string tokenString = tokenHandler.WriteToken(tokenConfig);

            return tokenString;
        }
    }
}