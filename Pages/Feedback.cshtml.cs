using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages;

// Users tell us what's broken, missing, or great; admins read it on
// Admin → Feedback. Logged-in only, so every message has a real sender an
// admin can actually help.
[Authorize]
public class FeedbackModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public FeedbackModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public static readonly string[] Categories = { "Bug", "Idea", "Praise", "Other" };

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Submitted { get; set; }
    public List<Feedback> MyFeedback { get; set; } = new();

    public class InputModel
    {
        [Required]
        [MaxLength(30)]
        public string Category { get; set; } = "Idea";

        [Required(ErrorMessage = "Write a message first.")]
        [MaxLength(2000)]
        [MinLength(5, ErrorMessage = "Tell us a little more than that 🙂")]
        public string Message { get; set; } = string.Empty;
    }

    public async Task OnGetAsync()
    {
        await LoadMyFeedbackAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadMyFeedbackAsync();
            return Page();
        }

        var category = Categories.Contains(Input.Category) ? Input.Category : "Other";

        _db.Feedbacks.Add(new Feedback
        {
            UserId = CurrentUserId(),
            Category = category,
            Message = Input.Message.Trim(),
            Status = "New",
            CreatedDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        Submitted = true;
        Input = new InputModel();
        ModelState.Clear();
        await LoadMyFeedbackAsync();
        return Page();
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task LoadMyFeedbackAsync()
    {
        var userId = CurrentUserId();
        MyFeedback = await _db.Feedbacks
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedDate)
            .ToListAsync();
    }
}
