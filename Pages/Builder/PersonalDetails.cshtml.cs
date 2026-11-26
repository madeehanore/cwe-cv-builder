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
public class PersonalDetailsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;
    private readonly IWebHostEnvironment _env;

    public PersonalDetailsModel(ApplicationDbContext db, GeminiService gemini, IWebHostEnvironment env)
    {
        _db = db;
        _gemini = gemini;
        _env = env;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public IFormFile? PhotoFile { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(30)]
        public string? PhoneNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? EmailAddress { get; set; }

        [MaxLength(150)]
        public string? Location { get; set; }

        [MaxLength(200)]
        public string? LinkedInUrl { get; set; }

        [MaxLength(1000)]
        public string? SummaryOriginal { get; set; }

        [MaxLength(1000)]
        public string? SummaryAIEnhanced { get; set; }

        public string? ExistingPhotoPath { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var details = await EnsureDetailsAsync(cv);
        Input = new InputModel
        {
            FullName = details.FullName,
            PhoneNumber = details.PhoneNumber,
            EmailAddress = details.EmailAddress,
            Location = details.Location,
            LinkedInUrl = details.LinkedInUrl,
            SummaryOriginal = details.SummaryOriginal,
            SummaryAIEnhanced = details.SummaryAIEnhanced,
            ExistingPhotoPath = details.ProfileImagePath
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var details = await EnsureDetailsAsync(cv);
        details.FullName = Input.FullName.Trim();
        details.PhoneNumber = Input.PhoneNumber?.Trim();
        details.EmailAddress = Input.EmailAddress?.Trim();
        details.Location = Input.Location?.Trim();
        details.LinkedInUrl = Input.LinkedInUrl?.Trim();
        details.SummaryOriginal = Input.SummaryOriginal?.Trim();
        details.SummaryAIEnhanced = Input.SummaryAIEnhanced?.Trim();

        if (PhotoFile is { Length: > 0 })
        {
            var savedPath = await SavePhotoAsync(PhotoFile, cv.CVId);
            if (savedPath is not null)
            {
                details.ProfileImagePath = savedPath;
            }
            else
            {
                // Save everything else, but tell the person why the photo didn't stick.
                await _db.SaveChangesAsync();
                ModelState.AddModelError(string.Empty,
                    "That photo couldn't be used — it needs to be a JPG or PNG under 3MB. Everything else was saved.");
                Input.ExistingPhotoPath = details.ProfileImagePath;
                return Page();
            }
        }

        cv.LastUpdated = DateTime.UtcNow;
        if (cv.CVTitle == "Untitled CV" && !string.IsNullOrWhiteSpace(details.FullName))
        {
            cv.CVTitle = $"{details.FullName}'s CV";
        }

        await _db.SaveChangesAsync();

        return RedirectToPage("/Builder/Education", new { cvId = cv.CVId });
    }

    // Called via fetch() from builder.js — returns the Gemini-rewritten summary
    // without a full page reload, matching the async pattern described in the IR.
    public async Task<IActionResult> OnPostEnhanceSummaryAsync([FromBody] EnhanceRequest request)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        try
        {
            var enhanced = await _gemini.EnhanceTextAsync(request.Text, "professional summary");
            return new JsonResult(new { enhancedText = enhanced });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 400 };
        }
    }

    // "Write it for me": drafts a summary from what's already saved in this CV,
    // for people who freeze at the describe-yourself box. Uses only real facts.
    public async Task<IActionResult> OnPostGenerateSummaryAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var cv = await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        var facts = new System.Text.StringBuilder();

        foreach (var e in await _db.Educations.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Education: {e.Qualification} at {e.Institution}" + (e.IsOngoing ? " (ongoing)" : ""));

        foreach (var w in await _db.WorkExperiences.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Work: {w.JobTitle} at {w.Employer} — {w.DescriptionAIEnhanced ?? w.DescriptionOriginal}");

        foreach (var v in await _db.VolunteerWorks.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Volunteering: {v.RoleTitle} at {v.Organisation}");

        foreach (var p in await _db.Projects.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Project: {p.ProjectTitle}" + (string.IsNullOrWhiteSpace(p.TechUsed) ? "" : $" ({p.TechUsed})"));

        var skills = await _db.Skills.Where(s => s.CVId == cv.CVId).Select(s => s.SkillName).ToListAsync();
        if (skills.Count > 0) facts.AppendLine("Skills: " + string.Join(", ", skills));

        if (facts.Length == 0)
        {
            return new JsonResult(new
            {
                error = "Add some content first — education, experience, or skills — then I'll have real facts to write from."
            })
            { StatusCode = 400 };
        }

        try
        {
            var summary = await _gemini.GenerateSummaryAsync(facts.ToString());
            return new JsonResult(new { enhancedText = summary });
        }
        catch (Exception ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 502 };
        }
    }

    public record EnhanceRequest(string Text);

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs
            .Include(c => c.PersonalDetails)
            .FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    // SelectTemplate creates the PersonalDetails row up front, but be defensive:
    // a missing row here would otherwise crash the whole step.
    private async Task<PersonalDetails> EnsureDetailsAsync(CV cv)
    {
        if (cv.PersonalDetails is not null) return cv.PersonalDetails;

        var details = new PersonalDetails { CVId = cv.CVId, FullName = string.Empty };
        _db.PersonalDetails.Add(details);
        await _db.SaveChangesAsync();
        cv.PersonalDetails = details;
        return details;
    }

    private async Task<string?> SavePhotoAsync(IFormFile file, int cvId)
    {
        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(ext)) return null;
        if (file.Length > 3 * 1024 * 1024) return null; // 3MB cap

        var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "profile-images");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"cv{cvId}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsFolder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"uploads/profile-images/{fileName}";
    }
}
