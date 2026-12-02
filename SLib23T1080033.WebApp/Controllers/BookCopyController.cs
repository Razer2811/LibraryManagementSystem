using Microsoft.AspNetCore.Mvc;

namespace SLib23T1080033.WebApp.Controllers
{
    public class BookCopyController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        public IActionResult CreateBookCopy()
        {
            return View();
        }

        public IActionResult EditBookCopy(int id)
        {
            return View();
        }

        public IActionResult DeleteBookCopy(int id)
        {
            return View();
        }
    }
}
