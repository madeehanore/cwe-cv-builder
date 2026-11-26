using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Template
{
    public int TemplateId { get; set; }

    [Required, MaxLength(100)]
    public string TemplateName { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? PreviewImagePath { get; set; }

    // Maps to a Razor partial view / CSS class used to render this template,
    // e.g. "classic", "modern-sidebar", "minimal"
    [Required, MaxLength(50)]
    public string LayoutKey { get; set; } = "classic";

    [MaxLength(300)]
    public string? Description { get; set; }

    public ICollection<CV> CVs { get; set; } = new List<CV>();
}
