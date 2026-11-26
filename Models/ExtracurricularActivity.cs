using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class ExtracurricularActivity
{
    [Key]
    public int ActivityId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string ActivityName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? RoleOrPosition { get; set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    [MaxLength(1000)]
    public string? DescriptionOriginal { get; set; }

    [MaxLength(1000)]
    public string? DescriptionAIEnhanced { get; set; }
}
