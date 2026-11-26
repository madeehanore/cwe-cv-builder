using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Education
{
    public int EducationId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string Institution { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Qualification { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? FieldOfStudy { get; set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsOngoing { get; set; }

    // e.g. "CGPA 3.75 / 4.00", "First Class Honours", "A-", "Band 5 MUET".
    // Free text on purpose — grading systems vary too much to enumerate.
    [MaxLength(60)]
    public string? Grade { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}
