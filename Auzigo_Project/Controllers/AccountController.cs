using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class AccountController : Controller
{
    [HttpGet]
    public IActionResult Login() => View();
}
