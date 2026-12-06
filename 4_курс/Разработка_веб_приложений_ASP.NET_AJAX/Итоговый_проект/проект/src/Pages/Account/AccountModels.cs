using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Hubs;

namespace VeloTracker.Pages.Account;

public sealed class LoginModel(UserManager<AppUser> users, SignInManager<AppUser> signIn) : PageModel
{
    [BindProperty] public LoginRequestDto Input { get; set; } = new("", "");
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is not null && !user.IsBlocked)
        {
            var result = await signIn.PasswordSignInAsync(user, Input.Password, false, lockoutOnFailure: true);
            if (result.Succeeded)
                return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl!) : RedirectToPage("/Index");
        }
        ModelState.AddModelError("", "Не удалось войти. Проверьте почту и пароль. После пяти неверных попыток вход закрывается на 15 минут.");
        return Page();
    }
}

public sealed class RegisterModel(AppDb db, UserManager<AppUser> users, SignInManager<AppUser> signIn) : PageModel
{
    [BindProperty] public RegisterInput Input { get; set; } = new();

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Index");
        if (!ModelState.IsValid) return Page();
        await using var tx = await db.Database.BeginTransactionAsync();
        var email = Input.Email.Trim();
        var user = new AppUser { Email = email, UserName = email, FullName = Input.FullName.Trim() };
        var result = await users.CreateAsync(user, Input.Password);
        if (result.Succeeded) result = await users.AddToRoleAsync(user, "User");
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Code switch
                {
                    "DuplicateEmail" or "DuplicateUserName" => "На эту почту уже зарегистрирован аккаунт.",
                    "PasswordRequiresDigit" => "В пароле должна быть хотя бы одна цифра.",
                    "PasswordTooShort" => "Пароль должен содержать минимум 6 символов.",
                    "InvalidUserName" => "Укажите корректный адрес почты.",
                    _ => "Не удалось зарегистрировать аккаунт."
                });
            return Page();
        }
        await tx.CommitAsync();
        await signIn.SignInAsync(user, isPersistent: false);
        return RedirectToPage("/Index");
    }

    public sealed class RegisterInput
    {
        [Required, StringLength(100), Display(Name = "Имя")] public string FullName { get; set; } = "";
        [Required, EmailAddress, StringLength(254), Display(Name = "Электронная почта")] public string Email { get; set; } = "";
        [Required, StringLength(128, MinimumLength = 6), DataType(DataType.Password), Display(Name = "Пароль")]
        public string Password { get; set; } = "";
        [Required, Compare(nameof(Password), ErrorMessage = "Пароли не совпадают."), DataType(DataType.Password), Display(Name = "Повторите пароль")]
        public string ConfirmPassword { get; set; } = "";
    }
}

[Authorize]
public sealed class LogoutModel(SignInManager<AppUser> signIn) : PageModel
{
    public IActionResult OnGet()
    {
        Response.Headers.Allow = "POST";
        return StatusCode(405);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await signIn.SignOutAsync();
        return RedirectToPage("/Index");
    }
}

[Authorize]
public sealed class ProfileModel(UserManager<AppUser> users) : PageModel
{
    [BindProperty] public ProfileInput Input { get; set; } = new();
    public string Email { get; private set; } = "";
    public IList<string> Roles { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        await ShowIdentity(user);
        Input = new ProfileInput { FullName = user.FullName, City = user.City, AvatarUrl = user.AvatarUrl };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        await ShowIdentity(user);
        if (!ModelState.IsValid) return Page();

        user.FullName = Input.FullName.Trim();
        user.City = Input.City?.Trim();
        user.AvatarUrl = Input.AvatarUrl?.Trim();
        if (!(await users.UpdateAsync(user)).Succeeded)
        {
            ModelState.AddModelError("", "Профиль не удалось сохранить. Попробуйте ещё раз.");
            return Page();
        }
        TempData["Message"] = "Профиль сохранён.";
        return RedirectToPage();
    }

    private async Task ShowIdentity(AppUser user)
    {
        Email = user.Email!;
        Roles = await users.GetRolesAsync(user);
    }

    public sealed class ProfileInput
    {
        [Required, StringLength(100), Display(Name = "Имя")] public string FullName { get; set; } = "";
        [StringLength(100), Display(Name = "Город")] public string? City { get; set; }
        [StringLength(2048), WebUrl, Display(Name = "Ссылка на аватар")] public string? AvatarUrl { get; set; }
    }
}
