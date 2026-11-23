using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class AccountController : Controller
{
    [HttpGet]
    public IActionResult Login() => View();
    public IActionResult SignUp() => View();
    public IActionResult ForgotPassword() => View();
    public IActionResult Account() => View();

}
