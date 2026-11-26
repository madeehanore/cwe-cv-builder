using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

// A first-class entity (not folded into WorkExperience) because helping users
// frame exactly this kind of experience professionally is the project's core
// differentiator — see IR Objective 1 and survey Q9.
public class VolunteerWork
{
    [Key]
    public int VolunteerId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string RoleTitle { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Organisation { get; set; } = string.Empty;

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsCurrent { get; set; }

    [MaxLength(1000)]
    public string? DescriptionOriginal { get; set; }

    [MaxLength(1000)]
    public string? DescriptionAIEnhanced { get; set; }
}
