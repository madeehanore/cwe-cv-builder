using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class SelectTemplateModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public SelectTemplateModel(ApplicationDbContext db)
    {
        _db = db;
    }

    // Present when arriving via "Change template" on an existing CV.
    // Absent when arriving via Dashboard's "+ New CV" — in that case we create fresh.
    [BindProperty(SupportsGet = true)]
    public int? CvId { get; set; }

    public List<Template> Templates { get; set; } = new();

    public async Task OnGetAsync()
    {
        Templates = await _db.Templates.OrderBy(t => t.TemplateId).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync(int templateId)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (CvId.HasValue)
        {
            // Changing the template on a CV that already exists — update in place,
            // don't spawn a duplicate.
            var existingCv = await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CvId.Value && c.UserId == userId);
            if (existingCv is null) return RedirectToPage("/Dashboard/Index");

            existingCv.TemplateId = templateId;
            existingCv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return RedirectToPage("/Builder/Preview", new { cvId = existingCv.CVId });
        }

        var cv = new CV
        {
            UserId = userId,
            TemplateId = templateId,
            CVTitle = "Untitled CV",
            CreatedDate = DateTime.UtcNow,
            LastUpdated = DateTime.UtcNow
        };
        _db.CVs.Add(cv);
        await _db.SaveChangesAsync();

        // PersonalDetails row is created up front so the next form always has
        // something to bind to — avoids a null-check branch on every field.
        _db.PersonalDetails.Add(new PersonalDetails { CVId = cv.CVId, FullName = string.Empty });
        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/PersonalDetails", new { cvId = cv.CVId });
    }
}
