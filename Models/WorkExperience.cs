using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class WorkExperience
{
    public int WorkExperienceId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string JobTitle { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Employer { get; set; } = string.Empty;

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsCurrent { get; set; }

    // What the user originally typed, in their own words
    [MaxLength(1000)]
    public string? DescriptionOriginal { get; set; }

    // The Gemini-rewritten, professional version
    [MaxLength(1000)]
    public string? DescriptionAIEnhanced { get; set; }
}
