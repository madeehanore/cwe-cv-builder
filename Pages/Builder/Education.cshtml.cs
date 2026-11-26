using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class EducationModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public EducationModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewEntryModel NewEntry { get; set; } = new();

    public List<Education> Entries { get; set; } = new();

    public class NewEntryModel
    {
        [Required(ErrorMessage = "Add the school or institution.")]
        [MaxLength(150)]
        public string Institution { get; set; } = string.Empty;

        [Required(ErrorMessage = "Add the qualification.")]
        [MaxLength(150)]
        public string Qualification { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? FieldOfStudy { get; set; }

        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public bool IsOngoing { get; set; }

        [MaxLength(60)]
        public string? Grade { get; set; }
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

        _db.Educations.Add(new Education
        {
            CVId = cv.CVId,
            Institution = NewEntry.Institution.Trim(),
            Qualification = NewEntry.Qualification.Trim(),
            FieldOfStudy = NewEntry.FieldOfStudy?.Trim(),
            StartDate = NewEntry.StartDate,
            EndDate = NewEntry.IsOngoing ? null : NewEntry.EndDate,
            IsOngoing = NewEntry.IsOngoing,
            Grade = string.IsNullOrWhiteSpace(NewEntry.Grade) ? null : NewEntry.Grade.Trim()
        });
        cv.LastUpdated = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/Education", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Educations.FirstOrDefaultAsync(e => e.EducationId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Educations.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/Education", new { cvId = cv.CVId });
    }

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadEntriesAsync(int cvId)
    {
        Entries = await _db.Educations
            .Where(e => e.CVId == cvId)
            .OrderByDescending(e => e.EducationId)
            .ToListAsync();
    }
}
