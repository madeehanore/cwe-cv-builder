using System.ComponentModel.DataAnnotations;
using System.Text;
using CWE.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UglyToad.PdfPig;

namespace CWE.Pages;

// Deliberately no [Authorize] — this is a public lead-generation tool for
// people who haven't made an account yet, per the request: "check their
// already existing CVs (that they made without using my website also)".
public class CheckCvModel : PageModel
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5MB
    private readonly GeminiService _gemini;

    public CheckCvModel(GeminiService gemini)
    {
        _gemini = gemini;
    }

    [BindProperty]
    public IFormFile? CvFile { get; set; }

    [BindProperty]
    [MaxLength(20000)]
    public string? PastedText { get; set; }

    public bool HasResult { get; set; }
    public int Score { get; set; }
    public List<string> Suggestions { get; set; } = new();
    public string GaugeColor { get; set; } = "var(--warning)";
    public string ScoreHeadline { get; set; } = "";
    public string? ErrorMessage { get; set; }

    public void OnGet() { }

    public IActionResult OnPostReset()
    {
        return RedirectToPage("/CheckCv");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        string? content = null;

        if (CvFile is { Length: > 0 })
        {
            if (CvFile.Length > MaxFileSizeBytes)
            {
                ErrorMessage = "That file is a bit too large — please keep it under 5MB.";
                return Page();
            }

            content = await ExtractTextAsync(CvFile);

            if (string.IsNullOrWhiteSpace(content))
            {
                ErrorMessage = "We couldn't read text from that file — it might be a scanned image rather than a text-based document. Try pasting the text instead.";
                return Page();
            }
        }
        else if (!string.IsNullOrWhiteSpace(PastedText))
        {
            content = PastedText;
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            ErrorMessage = "Upload a file or paste your CV text first.";
            return Page();
        }

        try
        {
            var result = await _gemini.AnalyzeAtsAsync(
                content,
                "Uploaded CV",
                "This CV was made outside CWE using unknown software — assess its actual text content and structure directly, since layout risk from CWE's own templates doesn't apply here.");

            Score = result.Score;
            Suggestions = result.Suggestions;
            HasResult = true;

            if (Score >= 75)
            {
                GaugeColor = "var(--success)";
                ScoreHeadline = "Strong — likely to pass most ATS filters.";
            }
            else if (Score >= 50)
            {
                GaugeColor = "var(--warning)";
                ScoreHeadline = "Decent, but a few changes would help.";
            }
            else
            {
                GaugeColor = "var(--danger)";
                ScoreHeadline = "At risk of being filtered out before a human sees it.";
            }
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }

    private static async Task<string?> ExtractTextAsync(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

        try
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer);
            buffer.Position = 0;

            if (ext == ".pdf")
            {
                using var document = PdfDocument.Open(buffer);
                var sb = new StringBuilder();
                foreach (var page in document.GetPages())
                {
                    sb.AppendLine(page.Text);
                }
                return sb.ToString();
            }

            if (ext == ".docx")
            {
                using var wordDoc = WordprocessingDocument.Open(buffer, false);
                var body = wordDoc.MainDocumentPart?.Document?.Body;
                var paragraphs = body?.Descendants<Paragraph>().Select(p => p.InnerText)
                    ?? Enumerable.Empty<string>();
                return string.Join("\n", paragraphs);
            }

            if (ext == ".txt")
            {
                using var reader = new StreamReader(buffer);
                return await reader.ReadToEndAsync();
            }

            return null;
        }
        catch (Exception)
        {
            // Corrupt file, password-protected PDF, unsupported internal format, etc.
            // Treated the same as "couldn't read it" — the person can paste text instead.
            return null;
        }
    }
}
