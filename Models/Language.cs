using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Language
{
    public int LanguageId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(50)]
    public string LanguageName { get; set; } = string.Empty;

    // "Basic", "Conversational", "Fluent", "Native" — enforced via a dropdown in the UI
    [Required, MaxLength(20)]
    public string ProficiencyLevel { get; set; } = "Conversational";
}
