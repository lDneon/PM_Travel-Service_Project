using System.Security.Claims;
using Auzigo.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Auzigo.Controllers;

public class AccountController : Controller
{
private readonly UserStore users;

public AccountController(UserStore users) => this.users = users;

[HttpGet]
public IActionResult Login(string? returnUrl = null)
{
ViewData["ReturnUrl"] = returnUrl;
return View();
}

[HttpPost, ValidateAntiForgeryToken]
public async Task<IActionResult> Login(string? username, string? password, string? returnUrl = null)
{
var user = users.Validate(username, password);
if (user is null)
{
ViewData["Error"] = "Incorrect username or password.";
ViewData["ReturnUrl"] = returnUrl;
return View();
}

var claims = new List<Claim>
{
new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
new(ClaimTypes.Name, user.Username),
new("joined", user.CreatedAt)
};
var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
return LocalRedirect(returnUrl);
return RedirectToAction(nameof(Account));
}

[HttpGet]
public IActionResult SignUp() => View();

[HttpPost, ValidateAntiForgeryToken]
public IActionResult SignUp(string? username, string? password)
{
if (!users.TryCreate(username, password, out var error))
{
ViewData["Error"] = error;
return View();
}

TempData["Message"] = "Account created. Please log in.";
return RedirectToAction(nameof(Login));
}

public IActionResult ForgotPassword() => View();

[Authorize]
public IActionResult Account()
{
ViewData["Username"] = User.Identity?.Name;
ViewData["DateJoined"] = User.FindFirst("joined")?.Value;
var preferences = users.GetPreferences(CurrentUserId());
ViewData["Budget"] = preferences.Budget;
ViewData["PreferredAirline"] = preferences.PreferredAirline;
return View();
}

[Authorize]
[HttpPost, ValidateAntiForgeryToken]
public IActionResult SavePreferences(string? budget, string? preferredAirline)
{
if (!users.TrySavePreferences(CurrentUserId(), budget, preferredAirline, out var error))
{
TempData["PreferencesError"] = error;
return RedirectToAction(nameof(Account));
}

TempData["PreferencesMessage"] = "Preferences saved.";
return RedirectToAction(nameof(Account));
}

[HttpPost, ValidateAntiForgeryToken]
public async Task<IActionResult> Logout()
{
await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
return RedirectToAction("Index", "Home");
}

private long CurrentUserId() =>
long.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
}
