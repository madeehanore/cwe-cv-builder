using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using CWE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class WorkExperienceModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;

    public WorkExperienceModel(ApplicationDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewEntryModel NewEntry { get; set; } = new();

    public List<WorkExperience> Entries { get; set; } = new();
    public string PersonalDetailsName { get; set; } = "Your name";
    public string? PersonalDetailsSummary { get; set; }

    public class NewEntryModel
    {
        [Required(ErrorMessage = "Add a role or title.")]
        [MaxLength(150)]
        public string JobTitle { get; set; } = string.Empty;

        [Required(ErrorMessage = "Add where this was.")]
        [MaxLength(150)]
        public string Employer { get; set; } = string.Empty;

        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public bool IsCurrent { get; set; }

        [MaxLength(1000)]
        public string? DescriptionOriginal { get; set; }

        [MaxLength(1000)]
        public string? DescriptionAIEnhanced { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        await LoadDisplayDataAsync(cv);
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!ModelState.IsValid)
        {
            await LoadDisplayDataAsync(cv);
            return Page();
        }

        _db.WorkExperiences.Add(new WorkExperience
        {
            CVId = cv.CVId,
            JobTitle = NewEntry.JobTitle.Trim(),
            Employer = NewEntry.Employer.Trim(),
            StartDate = NewEntry.StartDate,
            EndDate = NewEntry.IsCurrent ? null : NewEntry.EndDate,
            IsCurrent = NewEntry.IsCurrent,
            DescriptionOriginal = NewEntry.DescriptionOriginal?.Trim(),
            DescriptionAIEnhanced = NewEntry.DescriptionAIEnhanced?.Trim()
        });
        cv.LastUpdated = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/WorkExperience", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.WorkExperiences.FirstOrDefaultAsync(e => e.WorkExperienceId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.WorkExperiences.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/WorkExperience", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostEnhanceDescriptionAsync([FromBody] EnhanceRequest request)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        try
        {
            var enhanced = await _gemini.EnhanceTextAsync(request.Text, "work experience");
            return new JsonResult(new { enhancedText = enhanced });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 400 };
        }
    }

    // "Give me ideas": three honest example lines for the role they've typed,
    // so the description box never has to be faced empty.
    public async Task<IActionResult> OnPostSuggestIdeasAsync([FromBody] IdeasRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RoleTitle))
        {
            return new JsonResult(new { error = "Type your role or title first, then I can suggest ideas for it." }) { StatusCode = 400 };
        }

        try
        {
            var ideas = await _gemini.SuggestIdeasAsync(request.RoleTitle.Trim(), request.Organisation?.Trim() ?? "", "work experience");
            return new JsonResult(new { ideas });
        }
        catch (Exception ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 502 };
        }
    }

    public record IdeasRequest(string RoleTitle, string? Organisation);

    public record EnhanceRequest(string Text);

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadDisplayDataAsync(CV cv)
    {
        Entries = await _db.WorkExperiences
            .Where(e => e.CVId == cv.CVId)
            .OrderByDescending(e => e.WorkExperienceId)
            .ToListAsync();

        var details = await _db.PersonalDetails.FirstOrDefaultAsync(p => p.CVId == cv.CVId);
        if (details is not null)
        {
            PersonalDetailsName = string.IsNullOrWhiteSpace(details.FullName) ? "Your name" : details.FullName;
            PersonalDetailsSummary = details.SummaryAIEnhanced ?? details.SummaryOriginal;
        }
    }
}
