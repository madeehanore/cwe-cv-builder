using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Project
{
    public int ProjectId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string ProjectTitle { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? TechUsed { get; set; }

    [MaxLength(1000)]
    public string? DescriptionOriginal { get; set; }

    [MaxLength(1000)]
    public string? DescriptionAIEnhanced { get; set; }

    [MaxLength(250)]
    public string? ProjectLink { get; set; }
}
