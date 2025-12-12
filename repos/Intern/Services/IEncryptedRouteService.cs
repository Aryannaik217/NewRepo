using System.Collections.Generic;

namespace Intern_Managment.Services
{
    public record EncryptedRoute(string Token, string Controller, string Action);

    public interface IEncryptedRouteService
    {
        string GetToken(string controller, string action);
        string GetPath(string controller, string action);
        IEnumerable<EncryptedRoute> GetAllRoutes();

        bool TryResolveToken(string token, out (string controller, string action) route);
    }
}
