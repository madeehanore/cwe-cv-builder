using CWE.Data;
using CWE.Helpers;
using CWE.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CWE.Services;

/// <summary>
/// Renders a CV to a real, text-based PDF on the server with QuestPDF, so the
/// Download button saves a file instantly — no print dialog, no screenshots.
/// The five layouts mirror the Preview page templates, including the user's
/// accent colour, font pairing, density, text size, margins, photo and paper
/// choices. Pure managed .NET: runs fine on shared hosting.
/// </summary>
public class CvPdfService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;

    public CvPdfService(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // Same pairings as PreviewModel.FontPairings — the bundled TTFs in
    // wwwroot/fonts are registered at startup under these family names.
    private static readonly Dictionary<string, (string Heading, string Body)> Fonts = new()
    {
        ["friendly"] = ("Quicksand", "Public Sans"),
        ["classic"] = ("Lora", "Public Sans"),
        ["modern"] = ("Poppins", "Inter"),
        ["bold"] = ("Space Grotesk", "Public Sans"),
        ["elegant"] = ("Playfair Display", "Inter"),
        ["warm"] = ("Nunito", "Nunito Sans"),
    };

    private sealed record Style(
        string Heading,
        string Body,
        string Accent,
        string AccentSoft,
        string AccentBorder,
        float BaseSize,
        float SectionGap,
        float EntryGap,
        float Margin);

    private sealed record Section(string Title, Action<ColumnDescriptor> Render);

    private const string Ink = "#232734";
    private const string Muted = "#6A7180";
    private const string Rule = "#E7EAF0";

    public async Task<(byte[] Bytes, string FileName)?> RenderAsync(int cvId, int userId)
    {
        var cv = await _db.CVs.Include(c => c.Template).FirstOrDefaultAsync(c => c.CVId == cvId && c.UserId == userId);
        if (cv is null) return null;

        var details = await _db.PersonalDetails.FirstOrDefaultAsync(p => p.CVId == cvId);
        var work = (await _db.WorkExperiences.Where(e => e.CVId == cvId).ToListAsync())
            .OrderByDescending(e => e.IsCurrent).ThenByDescending(e => e.StartDate ?? DateOnly.MinValue).ThenBy(e => e.WorkExperienceId).ToList();
        var education = (await _db.Educations.Where(e => e.CVId == cvId).ToListAsync())
            .OrderByDescending(e => e.IsOngoing).ThenByDescending(e => e.StartDate ?? DateOnly.MinValue).ThenBy(e => e.EducationId).ToList();
        var volunteer = (await _db.VolunteerWorks.Where(e => e.CVId == cvId).ToListAsync())
            .OrderByDescending(e => e.IsCurrent).ThenByDescending(e => e.StartDate ?? DateOnly.MinValue).ThenBy(e => e.VolunteerId).ToList();
        var activities = (await _db.ExtracurricularActivities.Where(e => e.CVId == cvId).ToListAsync())
            .OrderByDescending(e => e.StartDate ?? DateOnly.MinValue).ThenBy(e => e.ActivityId).ToList();
        var projects = await _db.Projects.Where(e => e.CVId == cvId).OrderBy(e => e.ProjectId).ToListAsync();
        var skills = await _db.Skills.Where(x => x.CVId == cvId).OrderBy(x => x.SkillId).ToListAsync();
        var languages = await _db.Languages.Where(l => l.CVId == cvId).OrderBy(l => l.LanguageId).ToListAsync();
        var certs = await _db.Certifications.Where(c => c.CVId == cvId).OrderBy(c => c.CertificationId).ToListAsync();
        var hobbies = await _db.Hobbies.Where(h => h.CVId == cvId).OrderBy(h => h.HobbyId).ToListAsync();

        var layout = cv.Template?.LayoutKey ?? "clarity";
        var s = BuildStyle(cv, layout);
        var photo = LoadPhoto(cv, details);
        var summary = details?.SummaryAIEnhanced ?? details?.SummaryOriginal;
        var metaParts = new[] { details?.PhoneNumber, details?.EmailAddress, details?.Location, details?.LinkedInUrl }
            .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()).ToList();

        // ---- Build the (non-empty) sections in each template's order ----
        var summarySection = TextSection(s, "Summary", summary);
        var experienceSection = DatedSection(s, "Experience",
            work.Select(w => (w.JobTitle, w.Employer, DateRange.Format(w.StartDate, w.EndDate, w.IsCurrent), w.DescriptionAIEnhanced ?? w.DescriptionOriginal, (string?)null)).ToList());
        var educationSection = DatedSection(s, "Education",
            education.Select(e => (e.Qualification,
                e.Institution + (string.IsNullOrWhiteSpace(e.FieldOfStudy) ? "" : $" · {e.FieldOfStudy}"),
                DateRange.Format(e.StartDate, e.EndDate, e.IsOngoing),
                (string?)null,
                e.Grade)).ToList());
        var volunteerSection = DatedSection(s, "Volunteer work",
            volunteer.Select(v => (v.RoleTitle, v.Organisation, DateRange.Format(v.StartDate, v.EndDate, v.IsCurrent), v.DescriptionAIEnhanced ?? v.DescriptionOriginal, (string?)null)).ToList());
        var activitiesSection = DatedSection(s, "Activities",
            activities.Select(a => (a.ActivityName, a.RoleOrPosition ?? "", DateRange.Format(a.StartDate, a.EndDate), a.DescriptionAIEnhanced ?? a.DescriptionOriginal, (string?)null)).ToList());
        var projectsSection = DatedSection(s, "Projects",
            projects.Select(p => (p.ProjectTitle, p.TechUsed ?? "", "", p.DescriptionAIEnhanced ?? p.DescriptionOriginal, (string?)null)).ToList());
        var skillsSection = TextSection(s, "Skills", JoinList(skills.Select(x => x.SkillName)));
        var languagesSection = TextSection(s, "Languages", JoinList(languages.Select(l => $"{l.LanguageName} ({l.ProficiencyLevel})")));
        var certsSection = CertSection(s, certs);
        var hobbiesSection = TextSection(s, "Hobbies & interests", JoinList(hobbies.Select(h => h.HobbyName)));

        var paper = cv.PaperSize == "letter" ? PageSizes.Letter : PageSizes.A4;

        var document = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(paper);
                page.Margin(s.Margin);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(t => t.FontFamily(s.Body).FontSize(s.BaseSize).FontColor(Ink).LineHeight(1.45f));

                page.Content().Column(col =>
                {
                    switch (layout)
                    {
                        case "horizon":
                        {
                            var sidebar = NonEmpty(
                                TextSection(s, "Skills", JoinList(skills.Select(x => x.SkillName)), sidebar: true),
                                TextSection(s, "Languages", JoinList(languages.Select(l => $"{l.LanguageName} ({l.ProficiencyLevel})")), sidebar: true),
                                TextSection(s, "Certifications", JoinList(certs.Select(c => c.CertificateName)), sidebar: true));
                            var main = NonEmpty(summarySection, experienceSection, educationSection, volunteerSection, activitiesSection, projectsSection, hobbiesSection);

                            col.Item().Row(row =>
                            {
                                row.ConstantItem(160).Background(s.AccentSoft).Padding(14).Column(side =>
                                {
                                    if (photo is not null)
                                        side.Item().PaddingBottom(10).Height(64).AlignLeft().Image(photo).FitHeight();
                                    side.Item().Text(details?.FullName ?? "Your name")
                                        .FontFamily(s.Heading).FontSize(s.BaseSize * 1.55f).SemiBold().FontColor(Ink);
                                    foreach (var m in metaParts)
                                        side.Item().PaddingTop(3).Text(m).FontSize(s.BaseSize * 0.82f).FontColor(Muted);
                                    side.Item().PaddingTop(s.SectionGap);
                                    RenderSections(side, s, sidebar);
                                });
                                row.RelativeItem().PaddingLeft(18).Column(mainCol => RenderSections(mainCol, s, main));
                            });
                            break;
                        }
                        case "foundation":
                        {
                            RenderBanner(col, s, details, photo, metaParts, tinted: true);
                            RenderSections(col, s, NonEmpty(summarySection, educationSection, volunteerSection, activitiesSection, projectsSection, experienceSection, skillsSection, languagesSection, certsSection, hobbiesSection));
                            break;
                        }
                        case "momentum":
                        {
                            RenderBanner(col, s, details, photo, metaParts, tinted: false);
                            RenderSections(col, s, NonEmpty(summarySection, experienceSection, projectsSection, educationSection, volunteerSection, activitiesSection, skillsSection, languagesSection, certsSection, hobbiesSection));
                            break;
                        }
                        case "timeline":
                        {
                            RenderPlainHeader(col, s, details, photo, metaParts);
                            RenderSections(col, s, NonEmpty(summarySection));
                            var railSections = NonEmpty(experienceSection, educationSection, volunteerSection, activitiesSection, projectsSection);
                            if (railSections.Count > 0)
                            {
                                col.Item().BorderLeft(2).BorderColor(s.AccentBorder).PaddingLeft(14)
                                    .Column(rail => RenderSections(rail, s, railSections));
                            }
                            RenderSections(col, s, NonEmpty(skillsSection, languagesSection, certsSection, hobbiesSection));
                            break;
                        }
                        default: // clarity
                        {
                            RenderPlainHeader(col, s, details, photo, metaParts);
                            RenderSections(col, s, NonEmpty(summarySection, experienceSection, educationSection, volunteerSection, activitiesSection, projectsSection, skillsSection, languagesSection, certsSection, hobbiesSection));
                            break;
                        }
                    }
                });
            });
        });

        var rawName = details?.FullName is { Length: > 0 } n ? n : "My";
        var fileName = string.Concat(rawName.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')) + "_CV.pdf";
        return (document.GeneratePdf(), fileName);
    }

    // ---------- style ----------

    private static Style BuildStyle(CV cv, string layout)
    {
        var templateDefaultAccent = layout switch
        {
            "horizon" => "#1F6F5C",
            "foundation" => "#C98A2E",
            "timeline" => "#6B5CA5",
            _ => "#E85A42"
        };
        var accent = string.IsNullOrWhiteSpace(cv.AccentColorHex) ? templateDefaultAccent : cv.AccentColorHex!;
        var fonts = Fonts.TryGetValue(cv.FontPairingKey ?? "friendly", out var f) ? f : Fonts["friendly"];

        var baseSize = cv.FontScale switch { "small" => 9.2f, "large" => 10.8f, _ => 10f };
        var (sectionGap, entryGap) = cv.Density switch
        {
            "compact" => (10f, 5f),
            "spacious" => (22f, 12f),
            _ => (15f, 8f)
        };
        var margin = cv.PageMargins switch { "narrow" => 28f, "wide" => 56f, _ => 42f };

        return new Style(fonts.Heading, fonts.Body, accent,
            BlendWithWhite(accent, 0.11), BlendWithWhite(accent, 0.24),
            baseSize, sectionGap, entryGap, margin);
    }

    private static string BlendWithWhite(string hex, double amount)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(ch => $"{ch}{ch}"));
        if (hex.Length != 6) return "#EEEEEE";
        int r = Convert.ToInt32(hex[..2], 16), g = Convert.ToInt32(hex.Substring(2, 2), 16), b = Convert.ToInt32(hex.Substring(4, 2), 16);
        int Mix(int chn) => (int)Math.Round(255 - (255 - chn) * amount);
        return $"#{Mix(r):X2}{Mix(g):X2}{Mix(b):X2}";
    }

    private byte[]? LoadPhoto(CV cv, PersonalDetails? details)
    {
        if (!cv.ShowPhoto || string.IsNullOrEmpty(details?.ProfileImagePath)) return null;
        var path = Path.Combine(_env.WebRootPath, details.ProfileImagePath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    // ---------- section builders (return null when there's nothing to show) ----------

    private static List<Section> NonEmpty(params Section?[] sections) =>
        sections.Where(x => x is not null).Select(x => x!).ToList();

    private static string? JoinList(IEnumerable<string> items)
    {
        var list = items.Where(i => !string.IsNullOrWhiteSpace(i)).ToList();
        return list.Count == 0 ? null : string.Join("  ·  ", list);
    }

    private static Section? TextSection(Style s, string title, string? text, bool sidebar = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var size = sidebar ? s.BaseSize * 0.88f : s.BaseSize;
        return new Section(title, col => col.Item().Text(text.Trim()).FontSize(size));
    }

    private static Section? DatedSection(Style s, string title, List<(string Title, string Sub, string Dates, string? Description, string? Extra)> entries)
    {
        if (entries.Count == 0) return null;

        return new Section(title, col =>
        {
            foreach (var e in entries)
            {
                col.Item().PaddingBottom(s.EntryGap).Column(entry =>
                {
                    entry.Item().Row(row =>
                    {
                        row.RelativeItem().Text(e.Title).SemiBold().FontSize(s.BaseSize * 1.02f);
                        if (!string.IsNullOrWhiteSpace(e.Dates))
                            row.AutoItem().Text(e.Dates).FontColor(Muted).FontSize(s.BaseSize * 0.85f);
                    });
                    if (!string.IsNullOrWhiteSpace(e.Sub))
                        entry.Item().Text(e.Sub).FontColor(Muted).FontSize(s.BaseSize * 0.92f);
                    if (!string.IsNullOrWhiteSpace(e.Description))
                        entry.Item().PaddingTop(2).Text(e.Description!.Trim());
                    if (!string.IsNullOrWhiteSpace(e.Extra))
                        entry.Item().PaddingTop(1).Text(e.Extra!).FontColor(Muted).FontSize(s.BaseSize * 0.88f);
                });
            }
        });
    }

    private static Section? CertSection(Style s, List<Certification> certs)
    {
        if (certs.Count == 0) return null;

        return new Section("Certifications", col =>
        {
            foreach (var c in certs)
            {
                col.Item().PaddingBottom(3).Row(row =>
                {
                    row.RelativeItem().Text(text =>
                    {
                        text.Span(c.CertificateName).SemiBold();
                        if (!string.IsNullOrWhiteSpace(c.IssuingOrganisation))
                            text.Span($" — {c.IssuingOrganisation}").FontColor(Muted);
                    });
                    var issued = DateRange.FormatSingle(c.IssueDate);
                    if (!string.IsNullOrWhiteSpace(issued))
                        row.AutoItem().Text(issued).FontColor(Muted).FontSize(s.BaseSize * 0.85f);
                });
            }
        });
    }

    // ---------- rendering ----------

    private static void RenderSections(ColumnDescriptor col, Style s, List<Section> sections)
    {
        foreach (var section in sections)
        {
            col.Item().PaddingBottom(s.SectionGap).Column(sec =>
            {
                sec.Item().PaddingBottom(4).BorderBottom(1).BorderColor(Rule)
                    .Text(section.Title.ToUpperInvariant())
                    .FontFamily(s.Heading).FontSize(s.BaseSize * 0.82f).SemiBold()
                    .FontColor(s.Accent).LetterSpacing(0.08f);
                sec.Item().PaddingTop(6).Column(section.Render);
            });
        }
    }

    private static void RenderPlainHeader(ColumnDescriptor col, Style s, PersonalDetails? details, byte[]? photo, List<string> metaParts)
    {
        if (photo is not null)
            col.Item().PaddingBottom(8).Height(56).AlignLeft().Image(photo).FitHeight();
        col.Item().Text(details?.FullName ?? "Your name")
            .FontFamily(s.Heading).FontSize(s.BaseSize * 2.3f).SemiBold().FontColor(Ink);
        if (metaParts.Count > 0)
            col.Item().PaddingTop(2).Text(string.Join("  ·  ", metaParts)).FontColor(Muted).FontSize(s.BaseSize * 0.92f);
        col.Item().PaddingBottom(s.SectionGap);
    }

    private static void RenderBanner(ColumnDescriptor col, Style s, PersonalDetails? details, byte[]? photo, List<string> metaParts, bool tinted)
    {
        var bg = tinted ? s.AccentSoft : s.Accent;
        var nameColor = tinted ? Ink : "#FFFFFF";
        var metaColor = tinted ? Muted : "#FFF3F0";

        var banner = col.Item().Background(bg);
        if (tinted) banner = banner.BorderBottom(2.5f).BorderColor(s.Accent);

        banner.Padding(16).Row(row =>
        {
            if (photo is not null)
                row.AutoItem().PaddingRight(14).Height(52).Image(photo).FitHeight();
            row.RelativeItem().Column(inner =>
            {
                inner.Item().Text(details?.FullName ?? "Your name")
                    .FontFamily(s.Heading).FontSize(s.BaseSize * 2.1f).SemiBold().FontColor(nameColor);
                if (metaParts.Count > 0)
                    inner.Item().PaddingTop(2).Text(string.Join("  ·  ", metaParts)).FontColor(metaColor).FontSize(s.BaseSize * 0.9f);
            });
        });

        col.Item().PaddingBottom(s.SectionGap);
    }
}
