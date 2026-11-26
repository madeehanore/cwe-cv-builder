using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Skill
{
    public int SkillId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(100)]
    public string SkillName { get; set; } = string.Empty;

    // "Beginner", "Intermediate", "Advanced", "Expert"
    [Required, MaxLength(20)]
    public string ProficiencyLevel { get; set; } = "Intermediate";
}
