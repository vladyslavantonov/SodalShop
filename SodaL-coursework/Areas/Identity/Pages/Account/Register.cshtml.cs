using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SodaL_coursework.Data;
using SodaL_coursework.Security;

namespace SodaL_coursework.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<RegisterModel> _logger;

    public RegisterModel(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn,
        ApplicationDbContext context, ILogger<RegisterModel> logger)
    {
        _users = users;
        _signIn = signIn;
        _context = context;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();
    public string ReturnUrl { get; private set; } = "/";

    public sealed class InputModel
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;
        [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare(nameof(Password))]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl = null) => SetReturnUrl(returnUrl);

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        SetReturnUrl(returnUrl);
        if (!ModelState.IsValid) return Page();
        var user = new IdentityUser { UserName = Input.Email.Trim(), Email = Input.Email.Trim() };
        // Both operations share this scoped context. A role failure rolls back the account.
        await using (var transaction = await _context.Database.BeginTransactionAsync())
        {
            var created = await _users.CreateAsync(user, Input.Password);
            if (!created.Succeeded)
            {
                foreach (var error in created.Errors) ModelState.AddModelError(string.Empty, error.Description);
                return Page();
            }
            var assigned = await _users.AddToRoleAsync(user, AppRoles.Customer);
            if (!assigned.Succeeded)
            {
                _logger.LogError("Registration could not assign the Customer role; account creation was rolled back.");
                ModelState.AddModelError(string.Empty, "Не вдалося завершити реєстрацію. Спробуйте пізніше.");
                return Page();
            }
            await transaction.CommitAsync();
        }
        await _signIn.SignInAsync(user, isPersistent: false);
        return LocalRedirect(ReturnUrl);
    }

    private void SetReturnUrl(string? returnUrl) =>
        ReturnUrl = returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");
}
