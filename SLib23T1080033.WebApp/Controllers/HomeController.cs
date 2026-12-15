using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.WebApp.Models;
using System.Diagnostics;

namespace SLib23T1080033.WebApp.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly LoanService _loanService;

        public HomeController(ILogger<HomeController> logger, LoanService loanService)
        {
            _logger = logger;
            _loanService = loanService;
        }

        public async Task<IActionResult> Index()
        {
            var summary = await _loanService.GetDashboardSummaryAsync();
            return View(summary);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
