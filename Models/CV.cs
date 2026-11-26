using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class CV
{
    public int CVId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public int TemplateId { get; set; }
    public Template? Template { get; set; }

    [Required, MaxLength(150)]
    public string CVTitle { get; set; } = "Untitled CV";

    // "light" or "dark" — remembers the user's preferred viewing theme for this CV
    [MaxLength(10)]
    public string ThemeMode { get; set; } = "light";

    // Personalization — null means "use the template's default look"
    [MaxLength(9)]
    public string? AccentColorHex { get; set; }

    [MaxLength(20)]
    public string? FontPairingKey { get; set; }

    // Extended customization — all nullable/defaulted so existing rows keep working.
    // "compact" | "comfortable" | "spacious"
    [MaxLength(15)]
    public string Density { get; set; } = "comfortable";

    // "small" | "medium" | "large"
    [MaxLength(10)]
    public string FontScale { get; set; } = "medium";

    // Whether the profile photo is shown on the CV sheet
    public bool ShowPhoto { get; set; } = true;

    // "a4" | "letter" — PDF export paper size
    [MaxLength(10)]
    public string PaperSize { get; set; } = "a4";

    // "narrow" | "normal" | "wide" — page margins on the CV sheet and the PDF
    [MaxLength(10)]
    public string PageMargins { get; set; } = "normal";

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    public PersonalDetails? PersonalDetails { get; set; }
    public ICollection<Education> EducationEntries { get; set; } = new List<Education>();
    public ICollection<WorkExperience> WorkExperiences { get; set; } = new List<WorkExperience>();
    public ICollection<VolunteerWork> VolunteerWorks { get; set; } = new List<VolunteerWork>();
    public ICollection<ExtracurricularActivity> ExtracurricularActivities { get; set; } = new List<ExtracurricularActivity>();
    public ICollection<Project> Projects { get; set; } = new List<Project>();
    public ICollection<Certification> Certifications { get; set; } = new List<Certification>();
    public ICollection<Language> Languages { get; set; } = new List<Language>();
    public ICollection<Skill> Skills { get; set; } = new List<Skill>();
    public ICollection<Hobby> Hobbies { get; set; } = new List<Hobby>();
    public ICollection<ATSReport> ATSReports { get; set; } = new List<ATSReport>();
}
