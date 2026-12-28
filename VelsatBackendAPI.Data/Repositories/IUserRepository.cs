using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VelsatBackendAPI.Model;

namespace VelsatBackendAPI.Data.Repositories
{
    public interface IUserRepository
    {
        Task<Account> GetDetails(string accountID, string tipo);

        Task<bool> UpdateUser(Account account, string tipo);

        Task<bool> UpdatePassword(string accountID, string password, string tipo);

        Task<Account> ValidateUser(string accountID, string password, string tipo);

        // Login del conductor: fichas activas con ese DNI y esa clave (debería ser una sola).
        Task<IEnumerable<FichaConductor>> BuscarConductorPorDni(string dni, string clave);

        // Fichas activas que siguen correspondiendo a una sesión guardada (huella o PIN).
        Task<IEnumerable<FichaConductor>> BuscarConductorDeSesion(string usuario, string? codigo);

        // Nombres con los que la empresa muestra sus servicios (si no definió ninguno, lista vacía).
        Task<IEnumerable<ServicioEtiqueta>> GetServiciosEmpresa(string empresa);
    }
}
