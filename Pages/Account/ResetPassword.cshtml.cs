using System.ComponentModel.DataAnnotations;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Account;

public class ResetPasswordModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public ResetPasswordModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public string? Token { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool TokenIsValid { get; set; } = true;
    public bool ResetSuccess { get; set; }

    public class InputModel
    {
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
        TokenIsValid = await FindValidUserAsync() is not null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await FindValidUserAsync();
        if (user is null)
        {
            TokenIsValid = false;
            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, Input.NewPassword);
        user.PasswordResetToken = null;
        user.PasswordResetTokenExpiry = null;
        await _db.SaveChangesAsync();

        ResetSuccess = true;
        return Page();
    }

    private async Task<User?> FindValidUserAsync()
    {
        if (string.IsNullOrWhiteSpace(Token)) return null;

        return await _db.Users.FirstOrDefaultAsync(u =>
            u.PasswordResetToken == Token &&
            u.PasswordResetTokenExpiry != null &&
            u.PasswordResetTokenExpiry > DateTime.UtcNow);
    }
}
