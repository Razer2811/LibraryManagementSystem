using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SLib23T1080033.WebApp.Controllers
{
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
    public class ReturnController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
