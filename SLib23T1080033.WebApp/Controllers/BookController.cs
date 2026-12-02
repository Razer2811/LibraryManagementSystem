using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SLib23T1080033.WebApp.Controllers
{
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
    public class BookController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
        public IActionResult CreateBook()
        {
            return View();
        }

        public IActionResult EditBook(int id)
        {
            return View();
        }

        public IActionResult DeleteBook(int id)
        {
            return View();
        }
    }
}
