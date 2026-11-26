using CWE.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Admin;

// The admin's home page: a read-only analytics view of the whole site —
// growth, usage, ATS outcomes — plus the two queues that need attention
// (password reset requests and new feedback).
[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public IndexModel(ApplicationDbContext db)
    {
        _db = db;
    }

    // Headline stats
    public int TotalUsers { get; set; }
    public int NewThisWeek { get; set; }
    public int TotalCVs { get; set; }
    public int TotalAtsChecks { get; set; }
    public int? AvgAtsScore { get; set; }
    public int TotalPdfReadyCVs { get; set; }

    // Attention queues
    public int PendingResetRequests { get; set; }
    public int NewFeedbackCount { get; set; }

    // Signups per day, oldest → newest, exactly 14 entries
    public List<(DateTime Day, int Count)> SignupsByDay { get; set; } = new();

    // Template popularity
    public List<(string Template, int Count)> TemplateUsage { get; set; } = new();

    public record RecentFeedback(int FeedbackId, string UserName, string Category, string Message, DateTime CreatedDate, string Status);
    public List<RecentFeedback> LatestFeedback { get; set; } = new();

    public record RecentUser(int UserId, string FullName, string Email, DateTime CreatedDate);
    public List<RecentUser> LatestUsers { get; set; } = new();

    public async Task OnGetAsync()
    {
        TotalUsers = await _db.Users.CountAsync(u => u.Role != "Admin");
        var weekAgo = DateTime.UtcNow.AddDays(-7);
        NewThisWeek = await _db.Users.CountAsync(u => u.Role != "Admin" && u.CreatedDate >= weekAgo);
        TotalCVs = await _db.CVs.CountAsync();
        TotalAtsChecks = await _db.ATSReports.CountAsync();
        AvgAtsScore = TotalAtsChecks > 0 ? (int)Math.Round(await _db.ATSReports.AverageAsync(r => (double)r.Score)) : null;

        PendingResetRequests = await _db.Users.CountAsync(u => u.PasswordResetRequestedAt != null);
        NewFeedbackCount = await _db.Feedbacks.CountAsync(f => f.Status == "New");

        // ---- Signups, last 14 days (fill empty days with zero) ----
        var since = DateTime.UtcNow.Date.AddDays(-13);
        var rawSignups = await _db.Users
            .Where(u => u.Role != "Admin" && u.CreatedDate >= since)
            .GroupBy(u => u.CreatedDate.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToListAsync();

        for (var day = since; day <= DateTime.UtcNow.Date; day = day.AddDays(1))
        {
            SignupsByDay.Add((day, rawSignups.FirstOrDefault(s => s.Day == day)?.Count ?? 0));
        }

        // ---- Template popularity ----
        TemplateUsage = (await _db.CVs
            .GroupBy(c => c.Template!.TemplateName)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .ToListAsync())
            .Select(g => (g.Name, g.Count))
            .ToList();

        LatestFeedback = await _db.Feedbacks
            .OrderByDescending(f => f.CreatedDate)
            .Take(5)
            .Select(f => new RecentFeedback(f.FeedbackId, f.User!.FullName, f.Category, f.Message, f.CreatedDate, f.Status))
            .ToListAsync();

        LatestUsers = await _db.Users
            .Where(u => u.Role != "Admin")
            .OrderByDescending(u => u.CreatedDate)
            .Take(5)
            .Select(u => new RecentUser(u.UserId, u.FullName, u.Email, u.CreatedDate))
            .ToListAsync();
    }
}
