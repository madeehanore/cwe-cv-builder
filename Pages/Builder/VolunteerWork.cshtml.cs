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
public class VolunteerWorkModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;

    public VolunteerWorkModel(ApplicationDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewEntryModel NewEntry { get; set; } = new();

    public List<VolunteerWork> Entries { get; set; } = new();

    public class NewEntryModel
    {
        [Required(ErrorMessage = "Add what you did.")]
        [MaxLength(150)]
        public string RoleTitle { get; set; } = string.Empty;

        [Required(ErrorMessage = "Add where this was.")]
        [MaxLength(150)]
        public string Organisation { get; set; } = string.Empty;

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
        await LoadEntriesAsync(cv.CVId);
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!ModelState.IsValid)
        {
            await LoadEntriesAsync(cv.CVId);
            return Page();
        }

        _db.VolunteerWorks.Add(new VolunteerWork
        {
            CVId = cv.CVId,
            RoleTitle = NewEntry.RoleTitle.Trim(),
            Organisation = NewEntry.Organisation.Trim(),
            StartDate = NewEntry.StartDate,
            EndDate = NewEntry.IsCurrent ? null : NewEntry.EndDate,
            IsCurrent = NewEntry.IsCurrent,
            DescriptionOriginal = NewEntry.DescriptionOriginal?.Trim(),
            DescriptionAIEnhanced = NewEntry.DescriptionAIEnhanced?.Trim()
        });
        cv.LastUpdated = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/VolunteerWork", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.VolunteerWorks.FirstOrDefaultAsync(e => e.VolunteerId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.VolunteerWorks.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/VolunteerWork", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostEnhanceDescriptionAsync([FromBody] EnhanceRequest request)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        try
        {
            var enhanced = await _gemini.EnhanceTextAsync(request.Text, "volunteer work");
            return new JsonResult(new { enhancedText = enhanced });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 400 };
        }
    }

    public record EnhanceRequest(string Text);

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadEntriesAsync(int cvId)
    {
        Entries = await _db.VolunteerWorks
            .Where(e => e.CVId == cvId)
            .OrderByDescending(e => e.VolunteerId)
            .ToListAsync();
    }
}
