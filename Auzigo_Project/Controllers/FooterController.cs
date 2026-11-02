using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers
{
    public class FooterController : Controller
    {
        public IActionResult ContactUs() => View();
        public IActionResult AboutUs() => View();
        public IActionResult Mission() => View();
        public IActionResult Careers() => View();
        public IActionResult Help() => View();
    }
}
