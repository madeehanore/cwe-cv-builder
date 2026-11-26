using System.Security.Claims;
using System.Text;
using CWE.Data;
using CWE.Models;
using CWE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class AtsCheckerModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly GeminiService _gemini;

    public AtsCheckerModel(ApplicationDbContext db, GeminiService gemini)
    {
        _db = db;
        _gemini = gemini;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    public ATSReport? LatestReport { get; set; }
    public List<ATSReport> PastReports { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public string GaugeColor { get; set; } = "var(--warning)";
    public string ScoreHeadline { get; set; } = "";
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        await LoadReportsAsync(cv.CVId);
        return Page();
    }

    public async Task<IActionResult> OnPostRunCheckAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        try
        {
            var content = await CompileCvContentAsync(cv.CVId);
            var (templateName, templateNote) = GetTemplateContext(cv.Template?.LayoutKey);

            var result = await _gemini.AnalyzeAtsAsync(content, templateName, templateNote);

            _db.ATSReports.Add(new ATSReport
            {
                CVId = cv.CVId,
                Score = result.Score,
                Suggestions = string.Join("\n", result.Suggestions),
                CheckedDate = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadReportsAsync(cv.CVId);
        return Page();
    }

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.Include(c => c.Template).FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadReportsAsync(int cvId)
    {
        PastReports = await _db.ATSReports
            .Where(r => r.CVId == cvId)
            .OrderByDescending(r => r.CheckedDate)
            .ToListAsync();

        LatestReport = PastReports.FirstOrDefault();

        if (LatestReport is not null)
        {
            Suggestions = (LatestReport.Suggestions ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            if (LatestReport.Score >= 75)
            {
                GaugeColor = "var(--success)";
                ScoreHeadline = "Strong — likely to pass most ATS filters.";
            }
            else if (LatestReport.Score >= 50)
            {
                GaugeColor = "var(--warning)";
                ScoreHeadline = "Decent, but a few changes would help.";
            }
            else
            {
                GaugeColor = "var(--danger)";
                ScoreHeadline = "At risk of being filtered out — worth addressing the points below.";
            }
        }
    }

    private static (string Name, string Note) GetTemplateContext(string? layoutKey) => layoutKey switch
    {
        "horizon" => ("Horizon", "Two-column layout with a sidebar. Some older or stricter ATS parsers can scramble or skip sidebar content — factor this into the score and mention it as a suggestion if relevant."),
        "foundation" => ("Foundation", "Single-column layout with a banner header. Generally ATS-friendly."),
        "momentum" => ("Momentum", "Single-column layout with a bold full-width header band. Generally ATS-friendly; the header is plain text, not an image."),
        "timeline" => ("Timeline", "Single-column layout with a decorative timeline rail drawn in CSS. The content itself is plain, linear text — generally ATS-friendly."),
        _ => ("Clarity", "Single-column layout, designed to be ATS-friendly.")
    };

    private async Task<string> CompileCvContentAsync(int cvId)
    {
        var sb = new StringBuilder();

        var details = await _db.PersonalDetails.FirstOrDefaultAsync(p => p.CVId == cvId);
        if (details is not null)
        {
            sb.AppendLine($"Name: {details.FullName}");
            var summary = details.SummaryAIEnhanced ?? details.SummaryOriginal;
            if (!string.IsNullOrWhiteSpace(summary)) sb.AppendLine($"Summary: {summary}");
        }

        var work = await _db.WorkExperiences.Where(w => w.CVId == cvId).ToListAsync();
        if (work.Count > 0)
        {
            sb.AppendLine("\nWork Experience:");
            foreach (var w in work) sb.AppendLine($"- {w.JobTitle} at {w.Employer}: {w.DescriptionAIEnhanced ?? w.DescriptionOriginal}");
        }

        var edu = await _db.Educations.Where(e => e.CVId == cvId).ToListAsync();
        if (edu.Count > 0)
        {
            sb.AppendLine("\nEducation:");
            foreach (var e in edu) sb.AppendLine($"- {e.Qualification}, {e.Institution}");
        }

        var vol = await _db.VolunteerWorks.Where(v => v.CVId == cvId).ToListAsync();
        if (vol.Count > 0)
        {
            sb.AppendLine("\nVolunteer Work:");
            foreach (var v in vol) sb.AppendLine($"- {v.RoleTitle} at {v.Organisation}: {v.DescriptionAIEnhanced ?? v.DescriptionOriginal}");
        }

        var activities = await _db.ExtracurricularActivities.Where(a => a.CVId == cvId).ToListAsync();
        if (activities.Count > 0)
        {
            sb.AppendLine("\nActivities:");
            foreach (var a in activities) sb.AppendLine($"- {a.ActivityName} ({a.RoleOrPosition}): {a.DescriptionAIEnhanced ?? a.DescriptionOriginal}");
        }

        var projects = await _db.Projects.Where(p => p.CVId == cvId).ToListAsync();
        if (projects.Count > 0)
        {
            sb.AppendLine("\nProjects:");
            foreach (var p in projects) sb.AppendLine($"- {p.ProjectTitle} ({p.TechUsed}): {p.DescriptionAIEnhanced ?? p.DescriptionOriginal}");
        }

        var skills = await _db.Skills.Where(s => s.CVId == cvId).ToListAsync();
        if (skills.Count > 0) sb.AppendLine($"\nSkills: {string.Join(", ", skills.Select(s => s.SkillName))}");

        var languages = await _db.Languages.Where(l => l.CVId == cvId).ToListAsync();
        if (languages.Count > 0) sb.AppendLine($"Languages: {string.Join(", ", languages.Select(l => $"{l.LanguageName} ({l.ProficiencyLevel})"))}");

        var certs = await _db.Certifications.Where(c => c.CVId == cvId).ToListAsync();
        if (certs.Count > 0) sb.AppendLine($"Certifications: {string.Join(", ", certs.Select(c => c.CertificateName))}");

        var content = sb.ToString().Trim();
        return string.IsNullOrWhiteSpace(content) ? "(This CV is currently empty.)" : content;
    }
}
