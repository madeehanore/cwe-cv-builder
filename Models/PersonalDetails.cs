using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class PersonalDetails
{
    [Key]
    public int PersonalDetailId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [EmailAddress, MaxLength(150)]
    public string? EmailAddress { get; set; }

    [MaxLength(150)]
    public string? Location { get; set; }

    [MaxLength(200)]
    public string? LinkedInUrl { get; set; }

    // Relative path under wwwroot/uploads/profile-images/ once the user uploads a photo
    [MaxLength(250)]
    public string? ProfileImagePath { get; set; }

    [MaxLength(1000)]
    public string? SummaryOriginal { get; set; }

    // Gemini-rewritten version of the summary — kept separate so the user can
    // compare and choose which one to keep (see Objective 1 of the IR)
    [MaxLength(1000)]
    public string? SummaryAIEnhanced { get; set; }
}
