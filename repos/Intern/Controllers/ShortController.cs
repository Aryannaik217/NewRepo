using Microsoft.AspNetCore.Mvc;
using Intern_Managment.Services;

namespace Intern_Managment.Controllers
{
    [Route("s")]
    public class ShortController : Controller
    {
        private readonly IEncryptedRouteService _routes;

        public ShortController(IEncryptedRouteService routes)
        {
            _routes = routes;
        }

        [HttpGet("{token}")]
        public IActionResult RedirectTo(string token)
        {
            if (_routes.TryResolveToken(token, out var route))
            {
                return RedirectToAction(route.action, route.controller);
            }

            return NotFound();
        }
    }
}
