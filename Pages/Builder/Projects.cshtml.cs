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
public class ProjectsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;

    public ProjectsModel(ApplicationDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewEntryModel NewEntry { get; set; } = new();

    public List<Project> Entries { get; set; } = new();

    public class NewEntryModel
    {
        [Required(ErrorMessage = "Add a project name.")]
        [MaxLength(150)]
        public string ProjectTitle { get; set; } = string.Empty;

        [MaxLength(250)]
        public string? TechUsed { get; set; }

        [MaxLength(1000)]
        public string? DescriptionOriginal { get; set; }

        [MaxLength(1000)]
        public string? DescriptionAIEnhanced { get; set; }

        [MaxLength(250)]
        [Url(ErrorMessage = "Enter a full link starting with https://")]
        public string? ProjectLink { get; set; }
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

        _db.Projects.Add(new Project
        {
            CVId = cv.CVId,
            ProjectTitle = NewEntry.ProjectTitle.Trim(),
            TechUsed = NewEntry.TechUsed?.Trim(),
            DescriptionOriginal = NewEntry.DescriptionOriginal?.Trim(),
            DescriptionAIEnhanced = NewEntry.DescriptionAIEnhanced?.Trim(),
            ProjectLink = NewEntry.ProjectLink?.Trim()
        });
        cv.LastUpdated = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/Projects", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Projects.FirstOrDefaultAsync(e => e.ProjectId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Projects.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/Projects", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostEnhanceDescriptionAsync([FromBody] EnhanceRequest request)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        try
        {
            var enhanced = await _gemini.EnhanceTextAsync(request.Text, "personal project");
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
        Entries = await _db.Projects
            .Where(e => e.CVId == cvId)
            .OrderByDescending(e => e.ProjectId)
            .ToListAsync();
    }
}
