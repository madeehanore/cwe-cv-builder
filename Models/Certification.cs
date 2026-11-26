using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Certification
{
    public int CertificationId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(150)]
    public string CertificateName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? IssuingOrganisation { get; set; }

    public DateOnly? IssueDate { get; set; }

    [MaxLength(250)]
    public string? CredentialUrl { get; set; }
}
