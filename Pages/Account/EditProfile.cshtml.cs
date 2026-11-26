using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Account;

[Authorize]
public class EditProfileModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public EditProfileModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty]
    public ProfileInputModel ProfileInput { get; set; } = new();

    [BindProperty]
    public PasswordInputModel PasswordInput { get; set; } = new();

    public bool ProfileUpdateSuccess { get; set; }
    public bool PasswordChangeSuccess { get; set; }

    public class ProfileInputModel
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;
    }

    public class PasswordInputModel
    {
        [Required(ErrorMessage = "Enter your current password.")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a new password.")]
        [MinLength(8, ErrorMessage = "Use at least 8 characters.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords don't match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return RedirectToPage("/Account/Login");

        ProfileInput = new ProfileInputModel { FullName = user.FullName, Email = user.Email };
        return Page();
    }

    public async Task<IActionResult> OnPostUpdateProfileAsync()
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return RedirectToPage("/Account/Login");

        ModelState.ClearValidationState(nameof(PasswordInput));
        TryValidateModel(ProfileInput, nameof(ProfileInput));

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedEmail = ProfileInput.Email.Trim().ToLowerInvariant();
        var emailTaken = await _db.Users.AnyAsync(u => u.Email == normalizedEmail && u.UserId != user.UserId);
        if (emailTaken)
        {
            ModelState.AddModelError("ProfileInput.Email", "That email is already in use by another account.");
            return Page();
        }

        user.FullName = ProfileInput.FullName.Trim();
        user.Email = normalizedEmail;
        await _db.SaveChangesAsync();

        // Refresh the auth cookie so the new name/email show up immediately,
        // without forcing the person to log out and back in.
        await ReSignInAsync(user);

        ProfileUpdateSuccess = true;
        return Page();
    }

    public async Task<IActionResult> OnPostChangePasswordAsync()
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return RedirectToPage("/Account/Login");

        ProfileInput = new ProfileInputModel { FullName = user.FullName, Email = user.Email };
        ModelState.ClearValidationState(nameof(ProfileInput));
        TryValidateModel(PasswordInput, nameof(PasswordInput));

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, PasswordInput.CurrentPassword);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("PasswordInput.CurrentPassword", "That's not the right current password.");
            return Page();
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, PasswordInput.NewPassword);
        await _db.SaveChangesAsync();

        PasswordChangeSuccess = true;
        return Page();
    }

    private async Task<User?> GetCurrentUserAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId);
    }

    private async Task ReSignInAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
