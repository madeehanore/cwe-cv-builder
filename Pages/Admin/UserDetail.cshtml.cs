using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Admin;

// Read-only view of one user's account: their CVs, templates, and ATS history.
// Enough for an admin to understand "I'm stuck" support requests without
// being able to edit anyone's CV content.
[Authorize(Roles = "Admin")]
public class UserDetailModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public UserDetailModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int UserId { get; set; }

    public User? Subject { get; set; }

    public record CvRow(int CVId, string Title, string TemplateName, DateTime CreatedDate, DateTime LastUpdated, int SectionCount, int? BestAtsScore, DateTime? LastAtsCheck);
    public List<CvRow> CVs { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        Subject = await _db.Users.FirstOrDefaultAsync(u => u.UserId == UserId && u.Role != "Admin");
        if (Subject is null) return RedirectToPage("/Admin/Index");

        CVs = await _db.CVs
            .Where(c => c.UserId == UserId)
            .OrderByDescending(c => c.LastUpdated)
            .Select(c => new CvRow(
                c.CVId,
                c.CVTitle,
                c.Template!.TemplateName,
                c.CreatedDate,
                c.LastUpdated,
                c.EducationEntries.Count + c.WorkExperiences.Count + c.VolunteerWorks.Count
                    + c.ExtracurricularActivities.Count + c.Projects.Count + c.Skills.Count
                    + c.Languages.Count + c.Certifications.Count + c.Hobbies.Count,
                c.ATSReports.Max(r => (int?)r.Score),
                c.ATSReports.Max(r => (DateTime?)r.CheckedDate)))
            .ToListAsync();

        return Page();
    }
}
