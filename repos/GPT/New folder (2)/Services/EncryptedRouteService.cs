using System;
using System.Collections.Generic;
using System.Linq;
using Intern_Managment.Helpers;

namespace Intern_Managment.Services
{
    public class EncryptedRouteService : IEncryptedRouteService
    {
        private readonly Dictionary<(string controller, string action), string> _byControllerAction
            = new();

        private readonly List<EncryptedRoute> _routes = new();

        public EncryptedRouteService()
        {
            // LOGIN
            Register("Account", "Login");

            // HOME
            Register("Home", "Index");
            Register("Home", "Privacy");

            // DASHBOARDS
            Register("Dashboard", "Admin");
            Register("Dashboard", "Hr");
            Register("Dashboard", "DepartmentHead");
            Register("Dashboard", "Mentor");
            Register("Dashboard", "Intern");
        }

        private void Register(string controller, string action)
        {
            var key = (controller.ToLower(), action.ToLower());

            if (_byControllerAction.ContainsKey(key))
                return;

            var token = ShortUrlEncryptor.EncryptToken($"{controller}/{action}");

            _byControllerAction[key] = token;
            _routes.Add(new EncryptedRoute(token, controller, action));
        }

        public string GetToken(string controller, string action)
        {
            var key = (controller.ToLower(), action.ToLower());
            if (_byControllerAction.TryGetValue(key, out var token))
                return token;

            throw new InvalidOperationException($"No encrypted route registered for {controller}/{action}");
        }

        public string GetPath(string controller, string action)
        {
            var token = GetToken(controller, action);
            return "/" + token;
        }

        public IEnumerable<EncryptedRoute> GetAllRoutes() => _routes;
    }
}
