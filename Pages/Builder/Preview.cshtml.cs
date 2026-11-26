using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class PreviewModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly CWE.Services.CvPdfService _pdf;

    public PreviewModel(ApplicationDbContext db, CWE.Services.CvPdfService pdf)
    {
        _db = db;
        _pdf = pdf;
    }

    // One-click download: streams a server-rendered, text-based PDF.
    // GET so the button can be a plain fetch with no antiforgery ceremony.
    public async Task<IActionResult> OnGetDownloadPdfAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _pdf.RenderAsync(CVId, userId);
        if (result is null) return NotFound();

        var (bytes, fileName) = result.Value;
        return File(bytes, "application/pdf", fileName);
    }

    // Curated so every combination stays legible — not a free-for-all.
    public static readonly string[] AccentSwatches =
        { "#E85A42", "#1F6F5C", "#C98A2E", "#6B5CA5", "#2E6B9E", "#B23A63", "#0E7490", "#2F2F2F" };

    public static readonly Dictionary<string, (string Heading, string Body, string Label)> FontPairings = new()
    {
        ["friendly"] = ("Quicksand", "Public Sans", "Friendly"),
        ["classic"] = ("Lora", "Public Sans", "Classic"),
        ["modern"] = ("Poppins", "Inter", "Modern"),
        ["bold"] = ("Space Grotesk", "Public Sans", "Bold"),
        ["elegant"] = ("Playfair Display", "Inter", "Elegant"),
        ["warm"] = ("Nunito", "Nunito Sans", "Warm"),
    };

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    public CV? CVEntity { get; set; }
    public PersonalDetails? Details { get; set; }
    public Template? Template { get; set; }
    public List<WorkExperience> WorkExperiences { get; set; } = new();
    public List<Education> Educations { get; set; } = new();
    public List<VolunteerWork> VolunteerWorks { get; set; } = new();
    public List<ExtracurricularActivity> Activities { get; set; } = new();
    public List<Project> Projects { get; set; } = new();
    public List<Skill> Skills { get; set; } = new();
    public List<Language> Languages { get; set; } = new();
    public List<Certification> Certifications { get; set; } = new();
    public List<Hobby> Hobbies { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var cv = await _db.CVs.Include(c => c.Template).FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        CVEntity = cv;
        Template = cv.Template;
        Details = await _db.PersonalDetails.FirstOrDefaultAsync(p => p.CVId == cv.CVId);
        // Reverse-chronological within each section — the order recruiters expect.
        // Ongoing entries first, then by start date; undated entries keep insertion order at the end.
        WorkExperiences = (await _db.WorkExperiences.Where(e => e.CVId == cv.CVId).ToListAsync())
            .OrderByDescending(e => e.IsCurrent)
            .ThenByDescending(e => e.StartDate ?? DateOnly.MinValue)
            .ThenBy(e => e.WorkExperienceId)
            .ToList();
        Educations = (await _db.Educations.Where(e => e.CVId == cv.CVId).ToListAsync())
            .OrderByDescending(e => e.IsOngoing)
            .ThenByDescending(e => e.StartDate ?? DateOnly.MinValue)
            .ThenBy(e => e.EducationId)
            .ToList();
        VolunteerWorks = (await _db.VolunteerWorks.Where(e => e.CVId == cv.CVId).ToListAsync())
            .OrderByDescending(e => e.IsCurrent)
            .ThenByDescending(e => e.StartDate ?? DateOnly.MinValue)
            .ThenBy(e => e.VolunteerId)
            .ToList();
        Activities = (await _db.ExtracurricularActivities.Where(e => e.CVId == cv.CVId).ToListAsync())
            .OrderByDescending(e => e.StartDate ?? DateOnly.MinValue)
            .ThenBy(e => e.ActivityId)
            .ToList();
        Projects = await _db.Projects.Where(e => e.CVId == cv.CVId).OrderBy(e => e.ProjectId).ToListAsync();
        Skills = await _db.Skills.Where(s => s.CVId == cv.CVId).OrderBy(s => s.SkillId).ToListAsync();
        Languages = await _db.Languages.Where(l => l.CVId == cv.CVId).OrderBy(l => l.LanguageId).ToListAsync();
        Certifications = await _db.Certifications.Where(c => c.CVId == cv.CVId).OrderBy(c => c.CertificationId).ToListAsync();
        Hobbies = await _db.Hobbies.Where(h => h.CVId == cv.CVId).OrderBy(h => h.HobbyId).ToListAsync();

        ComputeStrength();

        return Page();
    }

    // ---------- CV Strength ----------
    // A transparent, rule-based score with the top next-steps. Deliberately not
    // AI: it must be instant, free, and identical every time the page loads.
    public int StrengthScore { get; private set; }
    public string StrengthLabel { get; private set; } = "";
    public List<string> StrengthTips { get; private set; } = new();

    private void ComputeStrength()
    {
        int score = 0;
        var tips = new List<(int Priority, string Tip)>();

        // Contact basics — 15
        bool hasContact = Details is not null
            && !string.IsNullOrWhiteSpace(Details.FullName)
            && !string.IsNullOrWhiteSpace(Details.EmailAddress);
        if (hasContact) score += 15;
        else tips.Add((0, "Add your name and email in Personal details — without them a recruiter can't reach you."));

        // Summary — 15 (10 for having one, 5 for decent length)
        var summary = Details?.SummaryAIEnhanced ?? Details?.SummaryOriginal;
        if (!string.IsNullOrWhiteSpace(summary))
        {
            score += 10;
            if (summary.Trim().Length >= 80) score += 5;
            else tips.Add((3, "Your summary is quite short — two or three sentences lands better than one."));
        }
        else tips.Add((1, "Write a short professional summary — or use \"Write it for me\" and let the AI draft one from your CV."));

        // Education — 15
        if (Educations.Count > 0) score += 15;
        else tips.Add((1, "Add at least one education entry — school counts, and ongoing studies count too."));

        // Experience of any kind — 20
        int expCount = WorkExperiences.Count + VolunteerWorks.Count + Activities.Count;
        if (expCount > 0)
        {
            score += 14;
            if (expCount >= 2) score += 6;
            else tips.Add((4, "One more experience entry — volunteering and school activities count — would strengthen this a lot."));
        }
        else tips.Add((1, "Add any experience: part-time work, volunteering, clubs, helping a family business. It all counts."));

        // Descriptions that say something — 10
        bool hasRichDescription =
            WorkExperiences.Any(w => (w.DescriptionAIEnhanced ?? w.DescriptionOriginal ?? "").Length >= 40)
            || VolunteerWorks.Any(v => (v.DescriptionAIEnhanced ?? v.DescriptionOriginal ?? "").Length >= 40)
            || Projects.Any(p => (p.DescriptionAIEnhanced ?? p.DescriptionOriginal ?? "").Length >= 40);
        if (hasRichDescription) score += 10;
        else if (expCount + Projects.Count > 0)
            tips.Add((2, "Expand at least one description — what you did, for whom, and how often. \"Improve my wording\" can help."));

        // Skills — 15 (scaled)
        if (Skills.Count >= 5) score += 15;
        else if (Skills.Count >= 3) { score += 10; tips.Add((4, "Two or three more skills would round this out — try \"Suggest skills with AI\".")); }
        else if (Skills.Count >= 1) { score += 5; tips.Add((2, "Aim for at least five skills — include practical and soft skills.")); }
        else tips.Add((1, "Add your skills — software, tools, customer service, anything you can genuinely do."));

        // Languages — 5
        if (Languages.Count > 0) score += 5;
        else tips.Add((5, "List the languages you speak — even conversational levels are worth showing."));

        // Projects or certifications — 5
        if (Projects.Count > 0 || Certifications.Count > 0) score += 5;
        else tips.Add((5, "A project or an online course certificate makes an entry-level CV noticeably stronger."));

        StrengthScore = Math.Min(score, 100);
        StrengthLabel = StrengthScore switch
        {
            >= 85 => "Excellent — ready to send",
            >= 65 => "Strong — nearly there",
            >= 40 => "Coming along",
            _ => "Just getting started"
        };
        StrengthTips = tips.OrderBy(t => t.Priority).Take(3).Select(t => t.Tip).ToList();
    }

    // Called via fetch() from the customize panel — saves the choice and returns
    // quietly; the panel already updated itself visually before this resolves.
    public async Task<IActionResult> OnPostUpdateCustomizationAsync([FromBody] CustomizationRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var cv = await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
        if (cv is null) return new JsonResult(new { error = "CV not found." }) { StatusCode = 404 };

        cv.AccentColorHex = string.IsNullOrWhiteSpace(request.AccentColorHex) ? null : request.AccentColorHex;
        cv.FontPairingKey = string.IsNullOrWhiteSpace(request.FontPairingKey) ? null : request.FontPairingKey;

        var validDensities = new[] { "compact", "comfortable", "spacious" };
        if (!string.IsNullOrWhiteSpace(request.Density) && validDensities.Contains(request.Density))
            cv.Density = request.Density;

        var validScales = new[] { "small", "medium", "large" };
        if (!string.IsNullOrWhiteSpace(request.FontScale) && validScales.Contains(request.FontScale))
            cv.FontScale = request.FontScale;

        if (request.ShowPhoto.HasValue)
            cv.ShowPhoto = request.ShowPhoto.Value;

        var validPapers = new[] { "a4", "letter" };
        if (!string.IsNullOrWhiteSpace(request.PaperSize) && validPapers.Contains(request.PaperSize))
            cv.PaperSize = request.PaperSize;

        var validMargins = new[] { "narrow", "normal", "wide" };
        if (!string.IsNullOrWhiteSpace(request.PageMargins) && validMargins.Contains(request.PageMargins))
            cv.PageMargins = request.PageMargins;

        cv.LastUpdated = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return new JsonResult(new { saved = true });
    }

    public record CustomizationRequest(
        string? AccentColorHex,
        string? FontPairingKey,
        string? Density,
        string? FontScale,
        bool? ShowPhoto,
        string? PaperSize,
        string? PageMargins);
}
