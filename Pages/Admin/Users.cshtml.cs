using System.Security.Claims;
using System.Security.Cryptography;
using CWE.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Admin;

// User management: see every registered user, help anyone who's locked out
// (their "forgot password" requests surface here), and remove accounts.
[Authorize(Roles = "Admin")]
public class UsersModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public UsersModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public record UserRow(
        int UserId,
        string FullName,
        string Email,
        string Role,
        DateTime CreatedDate,
        int CvCount,
        int AtsCheckCount,
        DateTime? LastActivity,
        DateTime? ResetRequestedAt);

    public List<UserRow> Users { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [TempData]
    public string? ActionMessage { get; set; }

    [TempData]
    public string? GeneratedResetLink { get; set; }

    public async Task OnGetAsync()
    {
        var query = _db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }

        // Users waiting on a password reset float to the top — they're the
        // ones actually blocked right now.
        Users = await query
            .OrderByDescending(u => u.PasswordResetRequestedAt.HasValue)
            .ThenByDescending(u => u.CreatedDate)
            .Select(u => new UserRow(
                u.UserId,
                u.FullName,
                u.Email,
                u.Role,
                u.CreatedDate,
                u.CVs.Count,
                u.CVs.SelectMany(c => c.ATSReports).Count(),
                u.CVs.Select(c => (DateTime?)c.LastUpdated).Max(),
                u.PasswordResetRequestedAt))
            .ToListAsync();
    }

    // Generates the reset link for a user — typically in response to the
    // "reset requested" badge — and clears the pending request.
    public async Task<IActionResult> OnPostResetLinkAsync(int userId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId);
        if (user is null) return RedirectToPage();

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        user.PasswordResetToken = token;
        user.PasswordResetTokenExpiry = DateTime.UtcNow.AddHours(1);
        user.PasswordResetRequestedAt = null;
        await _db.SaveChangesAsync();

        GeneratedResetLink = Url.Page("/Account/ResetPassword", pageHandler: null, values: new { token }, protocol: Request.Scheme);
        ActionMessage = $"Reset link for {user.FullName} ({user.Email}) — valid for 1 hour. Copy it and send it to them:";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostDeleteUserAsync(int userId)
    {
        var currentAdminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId);
        if (user is null) return RedirectToPage();

        if (user.Role == "Admin" || user.UserId == currentAdminId)
        {
            ActionMessage = "Admin accounts can't be deleted from here.";
            return RedirectToPage(new { Search });
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();

        ActionMessage = $"Deleted {user.FullName} ({user.Email}) and all their CVs.";
        return RedirectToPage(new { Search });
    }
}
