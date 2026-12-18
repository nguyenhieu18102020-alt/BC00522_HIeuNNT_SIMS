using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

public class AccountController : Controller
{
    private readonly AuthService _auth;

    public AccountController(AuthService auth) => _auth = auth;

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = _auth.Login(model.Username, model.Password);
        if (!result.Success || result.User is null)
        {
            // one general message: it does not reveal whether the username exists (TC08)
            ModelState.AddModelError("", "Invalid username or password. The attempt has been logged.");
            model.Password = "";
            return View(model);
        }

        var user = result.User;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        if (user.StudentId is not null) claims.Add(new Claim(SIMS.Web.Models.PrincipalExtensions.StudentIdClaim, user.StudentId));
        if (user.StaffId is not null) claims.Add(new Claim(SIMS.Web.Models.PrincipalExtensions.StaffIdClaim, user.StaffId));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Answers with status 403 and a page that names the role and the address that was refused (TC09).</summary>
    [AllowAnonymous]
    public IActionResult AccessDenied(string? returnUrl = null)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        var path = returnUrl ?? "/";
        var query = path.IndexOf('?');
        if (query >= 0) path = path[..query];
        return View(new AccessDeniedViewModel { Role = User.RoleName(), Path = path });
    }
}
