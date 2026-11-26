using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Dashboard;

[Authorize]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public IndexModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public List<CV> CVs { get; set; } = new();
    public string FirstName { get; set; } = string.Empty;

    // Per-CV completeness percentage (0–100), keyed by CVId
    public Dictionary<int, int> Completeness { get; set; } = new();

    // Stats strip
    public int? BestAtsScore { get; set; }
    public DateTime? LastActivity { get; set; }

    public async Task OnGetAsync()
    {
        var userId = CurrentUserId();
        FirstName = (User.FindFirstValue(ClaimTypes.Name) ?? "there").Split(' ')[0];

        CVs = await _db.CVs
            .Include(c => c.Template)
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.LastUpdated)
            .ToListAsync();

        LastActivity = CVs.Count > 0 ? CVs.Max(c => c.LastUpdated) : null;

        BestAtsScore = await _db.ATSReports
            .Where(r => r.CV!.UserId == userId)
            .OrderByDescending(r => r.Score)
            .Select(r => (int?)r.Score)
            .FirstOrDefaultAsync();

        foreach (var cv in CVs)
        {
            Completeness[cv.CVId] = await ComputeCompletenessAsync(cv.CVId);
        }
    }

    // ---------- Rename ----------
    public async Task<IActionResult> OnPostRenameAsync(int cvId, string newTitle)
    {
        var cv = await LoadOwnedCvAsync(cvId);
        if (cv is null) return RedirectToPage();

        newTitle = (newTitle ?? "").Trim();
        if (newTitle.Length is > 0 and <= 150)
        {
            cv.CVTitle = newTitle;
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage();
    }

    // ---------- Delete ----------
    public async Task<IActionResult> OnPostDeleteAsync(int cvId)
    {
        var cv = await LoadOwnedCvAsync(cvId);
        if (cv is null) return RedirectToPage();

        // Cascade delete configured in the DbContext removes every child section.
        _db.CVs.Remove(cv);
        await _db.SaveChangesAsync();

        return RedirectToPage();
    }

    // ---------- Duplicate ----------
    public async Task<IActionResult> OnPostDuplicateAsync(int cvId)
    {
        var userId = CurrentUserId();
        var source = await _db.CVs
            .Include(c => c.PersonalDetails)
            .Include(c => c.EducationEntries)
            .Include(c => c.WorkExperiences)
            .Include(c => c.VolunteerWorks)
            .Include(c => c.ExtracurricularActivities)
            .Include(c => c.Projects)
            .Include(c => c.Certifications)
            .Include(c => c.Languages)
            .Include(c => c.Skills)
            .Include(c => c.Hobbies)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.CVId == cvId && c.UserId == userId);

        if (source is null) return RedirectToPage();

        var copy = new CV
        {
            UserId = source.UserId,
            TemplateId = source.TemplateId,
            CVTitle = source.CVTitle.Length <= 143 ? source.CVTitle + " (copy)" : source.CVTitle,
            ThemeMode = source.ThemeMode,
            AccentColorHex = source.AccentColorHex,
            FontPairingKey = source.FontPairingKey,
            Density = source.Density,
            FontScale = source.FontScale,
            ShowPhoto = source.ShowPhoto,
            PaperSize = source.PaperSize,
            CreatedDate = DateTime.UtcNow,
            LastUpdated = DateTime.UtcNow
        };

        if (source.PersonalDetails is not null)
        {
            copy.PersonalDetails = new PersonalDetails
            {
                FullName = source.PersonalDetails.FullName,
                PhoneNumber = source.PersonalDetails.PhoneNumber,
                EmailAddress = source.PersonalDetails.EmailAddress,
                Location = source.PersonalDetails.Location,
                LinkedInUrl = source.PersonalDetails.LinkedInUrl,
                ProfileImagePath = source.PersonalDetails.ProfileImagePath,
                SummaryOriginal = source.PersonalDetails.SummaryOriginal,
                SummaryAIEnhanced = source.PersonalDetails.SummaryAIEnhanced
            };
        }

        foreach (var e in source.EducationEntries)
            copy.EducationEntries.Add(new Education { Institution = e.Institution, Qualification = e.Qualification, FieldOfStudy = e.FieldOfStudy, StartDate = e.StartDate, EndDate = e.EndDate, IsOngoing = e.IsOngoing, Grade = e.Grade, Notes = e.Notes });

        foreach (var w in source.WorkExperiences)
            copy.WorkExperiences.Add(new WorkExperience { JobTitle = w.JobTitle, Employer = w.Employer, StartDate = w.StartDate, EndDate = w.EndDate, IsCurrent = w.IsCurrent, DescriptionOriginal = w.DescriptionOriginal, DescriptionAIEnhanced = w.DescriptionAIEnhanced });

        foreach (var v in source.VolunteerWorks)
            copy.VolunteerWorks.Add(new VolunteerWork { RoleTitle = v.RoleTitle, Organisation = v.Organisation, StartDate = v.StartDate, EndDate = v.EndDate, IsCurrent = v.IsCurrent, DescriptionOriginal = v.DescriptionOriginal, DescriptionAIEnhanced = v.DescriptionAIEnhanced });

        foreach (var a in source.ExtracurricularActivities)
            copy.ExtracurricularActivities.Add(new ExtracurricularActivity { ActivityName = a.ActivityName, RoleOrPosition = a.RoleOrPosition, StartDate = a.StartDate, EndDate = a.EndDate, DescriptionOriginal = a.DescriptionOriginal, DescriptionAIEnhanced = a.DescriptionAIEnhanced });

        foreach (var p in source.Projects)
            copy.Projects.Add(new Project { ProjectTitle = p.ProjectTitle, TechUsed = p.TechUsed, DescriptionOriginal = p.DescriptionOriginal, DescriptionAIEnhanced = p.DescriptionAIEnhanced, ProjectLink = p.ProjectLink });

        foreach (var c in source.Certifications)
            copy.Certifications.Add(new Certification { CertificateName = c.CertificateName, IssuingOrganisation = c.IssuingOrganisation, IssueDate = c.IssueDate, CredentialUrl = c.CredentialUrl });

        foreach (var l in source.Languages)
            copy.Languages.Add(new Language { LanguageName = l.LanguageName, ProficiencyLevel = l.ProficiencyLevel });

        foreach (var s in source.Skills)
            copy.Skills.Add(new Skill { SkillName = s.SkillName, ProficiencyLevel = s.ProficiencyLevel });

        foreach (var h in source.Hobbies)
            copy.Hobbies.Add(new Hobby { HobbyName = h.HobbyName });

        _db.CVs.Add(copy);
        await _db.SaveChangesAsync();

        return RedirectToPage();
    }

    // ---------- Helpers ----------
    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<CV?> LoadOwnedCvAsync(int cvId)
    {
        var userId = CurrentUserId();
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == cvId && c.UserId == userId);
    }

    // A CV is "complete" when its core sections have content — eight checks,
    // weighted toward what matters most on a first-jobber's CV.
    private async Task<int> ComputeCompletenessAsync(int cvId)
    {
        var details = await _db.PersonalDetails.FirstOrDefaultAsync(p => p.CVId == cvId);

        int earned = 0, total = 8;

        if (details is not null && !string.IsNullOrWhiteSpace(details.FullName)) earned++;
        if (details is not null && (!string.IsNullOrWhiteSpace(details.SummaryOriginal) || !string.IsNullOrWhiteSpace(details.SummaryAIEnhanced))) earned++;
        if (await _db.Educations.AnyAsync(e => e.CVId == cvId)) earned++;
        if (await _db.WorkExperiences.AnyAsync(e => e.CVId == cvId)
            || await _db.VolunteerWorks.AnyAsync(e => e.CVId == cvId)
            || await _db.ExtracurricularActivities.AnyAsync(e => e.CVId == cvId)) earned++;
        if (await _db.Projects.AnyAsync(e => e.CVId == cvId)) earned++;
        if (await _db.Skills.AnyAsync(e => e.CVId == cvId)) earned++;
        if (await _db.Languages.AnyAsync(e => e.CVId == cvId)) earned++;
        if (await _db.Certifications.AnyAsync(e => e.CVId == cvId)
            || await _db.Hobbies.AnyAsync(e => e.CVId == cvId)) earned++;

        return (int)Math.Round(earned * 100.0 / total);
    }
}
