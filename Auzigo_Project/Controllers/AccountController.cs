using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

// Account storage and authentication are not part of the current database contract.
// These informational routes never accept credentials or imply a signed-in session.
public class AccountController : Controller
{
    [HttpGet] public IActionResult Login() => View();
    [HttpGet] public IActionResult SignUp() => View();
    [HttpGet] public IActionResult ForgotPassword() => View();
    [HttpGet] public IActionResult Account() => View("account");
}
