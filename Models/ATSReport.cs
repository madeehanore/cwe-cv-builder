using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class ATSReport
{
    [Key]
    public int ReportId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Range(0, 100)]
    public int Score { get; set; }

    // Stored as a simple newline/JSON-delimited list of suggestions returned by
    // the Gemini-powered ATS check — kept as plain text to avoid over-engineering
    // a separate suggestions table for what is essentially disposable feedback
    public string? Suggestions { get; set; }

    public DateTime CheckedDate { get; set; } = DateTime.UtcNow;
}
