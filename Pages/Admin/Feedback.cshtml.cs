using CWE.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Admin;

[Authorize(Roles = "Admin")]
public class FeedbackModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public FeedbackModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public record FeedbackRow(int FeedbackId, string UserName, string UserEmail, string Category, string Message, string Status, DateTime CreatedDate);
    public List<FeedbackRow> Items { get; set; } = new();

    // "all" | "new" — quick filter tabs
    [BindProperty(SupportsGet = true)]
    public string Filter { get; set; } = "all";

    public int NewCount { get; set; }

    public async Task OnGetAsync()
    {
        NewCount = await _db.Feedbacks.CountAsync(f => f.Status == "New");

        var query = _db.Feedbacks.AsQueryable();
        if (Filter == "new")
        {
            query = query.Where(f => f.Status == "New");
        }

        Items = await query
            .OrderByDescending(f => f.CreatedDate)
            .Select(f => new FeedbackRow(f.FeedbackId, f.User!.FullName, f.User.Email, f.Category, f.Message, f.Status, f.CreatedDate))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleReadAsync(int feedbackId)
    {
        var item = await _db.Feedbacks.FirstOrDefaultAsync(f => f.FeedbackId == feedbackId);
        if (item is not null)
        {
            item.Status = item.Status == "New" ? "Read" : "New";
            await _db.SaveChangesAsync();
        }
        return RedirectToPage(new { Filter });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int feedbackId)
    {
        var item = await _db.Feedbacks.FirstOrDefaultAsync(f => f.FeedbackId == feedbackId);
        if (item is not null)
        {
            _db.Feedbacks.Remove(item);
            await _db.SaveChangesAsync();
        }
        return RedirectToPage(new { Filter });
    }
}
