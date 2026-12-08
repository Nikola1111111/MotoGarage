using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MotoGarage.Data;

namespace MotoGarage.Controllers;

public class Credentials
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(128), DataType(DataType.Password)] public string Password { get; set; } = "";
}

public class AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) : Controller
{
    public IActionResult Register() => View(new Credentials());

    [HttpPost]
    public async Task<IActionResult> Register(Credentials input)
    {
        if (!ModelState.IsValid)
            return View(input);
        var user = new IdentityUser { UserName = input.Email.Trim(), Email = input.Email.Trim() };
        var result = await users.CreateAsync(user, input.Password);
        if (result.Succeeded)
        {
            var role = await users.AddToRoleAsync(user, IdentitySeed.User);
            if (!role.Succeeded)
            {
                await users.DeleteAsync(user);
                throw new InvalidOperationException("Failed to assign default role.");
            }
            await signIn.SignInAsync(user, false);
            return RedirectToAction("Index", "Maintenance");
        }
        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);
        return View(input);
    }

    public IActionResult Login(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new Credentials());
    }

    [HttpPost]
    public async Task<IActionResult> Login(Credentials input, string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
            return View(input);
        var result = await signIn.PasswordSignInAsync(input.Email.Trim(), input.Password, false, true);
        if (result.Succeeded)
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
        ModelState.AddModelError("", "Входът е неуспешен. Провери данните или опитай по-късно.");
        return View(input);
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return View();
    }
}
