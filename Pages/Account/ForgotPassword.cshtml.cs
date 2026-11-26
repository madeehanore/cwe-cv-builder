using System.ComponentModel.DataAnnotations;
using CWE.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Account;

// No email service is configured for this project, so "forgot password" is a
// request queue: the user asks here, the admin sees the request on
// Admin → Users, generates the actual reset link there, and sends it to the
// person. Nothing secret is ever shown to the (unauthenticated) requester.
public class ForgotPasswordModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public ForgotPasswordModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool RequestReceived { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email.")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedEmail = Input.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user is not null)
        {
            user.PasswordResetRequestedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        // Same confirmation regardless of whether the email exists, so the page
        // itself doesn't reveal which emails are registered.
        RequestReceived = true;
        return Page();
    }
}
