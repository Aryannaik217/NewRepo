using System;
using System.Collections.Generic;
using Intern_Managment.Helpers;

namespace Intern_Managment.Services
{
    public class EncryptedRouteService : IEncryptedRouteService
    {
        // Use default dictionary and normalize keys when adding/looking up.
        private readonly Dictionary<(string controller, string action), string> _byControllerAction = new();
        private readonly Dictionary<string, (string controller, string action)> _byToken = new();
        private readonly List<EncryptedRoute> _routes = new();

        public EncryptedRouteService()
        {
            // Your requested pages
            Register("Home", "Index");
            Register("Home", "Privacy");

            Register("Account", "SelectRole");

            Register("Admin", "Userlist");
            Register("Admin", "ApprovedRequests");
            Register("Account", "CreateUser");

            Register("Dashboard", "DepartmentHeadApprovals");
            Register("Dashboard", "DepartmentHeadLastYearInterns");

            Register("Internship", "Initiate");

            // typos included (if you want)
            Register("Admin", "Dadhboard");
        }

        private void Register(string controller, string action)
        {
            // normalize here — use ToLowerInvariant for consistent keys
            var key = (controller.ToLowerInvariant(), action.ToLowerInvariant());

            if (_byControllerAction.ContainsKey(key)) return;

            var token = ShortUrlEncryptor.DeterministicToken($"{controller}/{action}");

            _byControllerAction[key] = token;
            _byToken[token] = (controller, action);

            _routes.Add(new EncryptedRoute(token, controller, action));
        }

        public string GetToken(string controller, string action)
        {
            var key = (controller.ToLowerInvariant(), action.ToLowerInvariant());
            if (_byControllerAction.TryGetValue(key, out var token)) return token;
            throw new InvalidOperationException($"Encrypted route not found for {controller}/{action}");
        }

        public string GetPath(string controller, string action) => "/s/" + GetToken(controller, action);

        public IEnumerable<EncryptedRoute> GetAllRoutes() => _routes;

        public bool TryResolveToken(string token, out (string controller, string action) route) =>
            _byToken.TryGetValue(token, out route);
    }
}
