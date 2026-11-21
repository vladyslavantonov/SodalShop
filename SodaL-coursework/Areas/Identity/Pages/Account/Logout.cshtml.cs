using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SodaL_coursework.Extensions;

namespace SodaL_coursework.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LogoutModel : PageModel
{
    private readonly SignInManager<IdentityUser> _signIn;

    public LogoutModel(SignInManager<IdentityUser> signIn) => _signIn = signIn;

    public string ReturnUrl { get; private set; } = "/";

    // GET displays confirmation only; logout and cart clearing require a protected POST.
    public void OnGet(string? returnUrl = null) => SetReturnUrl(returnUrl);

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        SetReturnUrl(returnUrl);
        await _signIn.SignOutAsync();
        HttpContext.Session.Remove(CartSession.Key);
        HttpContext.Session.Remove(CartSession.RevisionKey);
        HttpContext.Session.Remove(CheckoutSession.Key);
        HttpContext.Session.Remove(ComparisonSession.Key);
        return LocalRedirect(ReturnUrl);
    }

    private void SetReturnUrl(string? returnUrl) =>
        ReturnUrl = returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");
}
