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
public class SkillsLanguagesModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;

    public SkillsLanguagesModel(ApplicationDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewSkillModel NewSkill { get; set; } = new();

    [BindProperty]
    public NewLanguageModel NewLanguage { get; set; } = new();

    public List<Skill> Skills { get; set; } = new();
    public List<Language> Languages { get; set; } = new();

    public class NewSkillModel
    {
        [Required(ErrorMessage = "Add a skill name.")]
        [MaxLength(100)]
        public string SkillName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string ProficiencyLevel { get; set; } = "Intermediate";
    }

    public class NewLanguageModel
    {
        [Required(ErrorMessage = "Add a language name.")]
        [MaxLength(50)]
        public string LanguageName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string ProficiencyLevel { get; set; } = "Conversational";
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");
        await LoadEntriesAsync(cv.CVId);
        return Page();
    }

    public async Task<IActionResult> OnPostAddSkillAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!string.IsNullOrWhiteSpace(NewSkill.SkillName))
        {
            _db.Skills.Add(new Skill
            {
                CVId = cv.CVId,
                SkillName = NewSkill.SkillName.Trim(),
                ProficiencyLevel = NewSkill.ProficiencyLevel
            });
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/SkillsLanguages", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteSkillAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Skills.FirstOrDefaultAsync(e => e.SkillId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Skills.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/SkillsLanguages", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostAddLanguageAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!string.IsNullOrWhiteSpace(NewLanguage.LanguageName))
        {
            _db.Languages.Add(new Language
            {
                CVId = cv.CVId,
                LanguageName = NewLanguage.LanguageName.Trim(),
                ProficiencyLevel = NewLanguage.ProficiencyLevel
            });
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/SkillsLanguages", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteLanguageAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Languages.FirstOrDefaultAsync(e => e.LanguageId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Languages.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/SkillsLanguages", new { cvId = cv.CVId });
    }

    // "Suggest skills with AI": reads what's already in this CV and proposes
    // skills the person could honestly list. Returned as chips in the UI.
    public async Task<IActionResult> OnPostSuggestSkillsAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        var facts = new System.Text.StringBuilder();

        foreach (var e in await _db.Educations.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Education: {e.Qualification}, {e.FieldOfStudy} at {e.Institution}");

        foreach (var w in await _db.WorkExperiences.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Work: {w.JobTitle} at {w.Employer} — {w.DescriptionAIEnhanced ?? w.DescriptionOriginal}");

        foreach (var v in await _db.VolunteerWorks.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Volunteering: {v.RoleTitle} — {v.DescriptionAIEnhanced ?? v.DescriptionOriginal}");

        foreach (var p in await _db.Projects.Where(e => e.CVId == cv.CVId).ToListAsync())
            facts.AppendLine($"Project: {p.ProjectTitle} using {p.TechUsed} — {p.DescriptionAIEnhanced ?? p.DescriptionOriginal}");

        if (facts.Length == 0)
        {
            return new JsonResult(new
            {
                error = "Add some experience, education, or projects first — then I can suggest skills based on what you've done."
            })
            { StatusCode = 400 };
        }

        var existing = await _db.Skills.Where(s => s.CVId == cv.CVId).Select(s => s.SkillName).ToListAsync();

        try
        {
            var suggestions = await _gemini.SuggestSkillsAsync(facts.ToString(), string.Join(", ", existing));
            return new JsonResult(new { skills = suggestions });
        }
        catch (Exception ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = 502 };
        }
    }

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadEntriesAsync(int cvId)
    {
        Skills = await _db.Skills.Where(s => s.CVId == cvId).OrderByDescending(s => s.SkillId).ToListAsync();
        Languages = await _db.Languages.Where(l => l.CVId == cvId).OrderByDescending(l => l.LanguageId).ToListAsync();
    }
}
