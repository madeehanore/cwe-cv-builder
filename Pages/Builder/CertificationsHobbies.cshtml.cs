using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CWE.Data;
using CWE.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CWE.Pages.Builder;

[Authorize]
public class CertificationsHobbiesModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public CertificationsHobbiesModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int CVId { get; set; }

    [BindProperty]
    public NewCertificationModel NewCertification { get; set; } = new();

    [BindProperty]
    public NewHobbyModel NewHobby { get; set; } = new();

    public List<Certification> Certifications { get; set; } = new();
    public List<Hobby> Hobbies { get; set; } = new();

    public class NewCertificationModel
    {
        [Required(ErrorMessage = "Add the certificate name.")]
        [MaxLength(150)]
        public string CertificateName { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? IssuingOrganisation { get; set; }

        public DateOnly? IssueDate { get; set; }

        [MaxLength(250)]
        public string? CredentialUrl { get; set; }
    }

    public class NewHobbyModel
    {
        [Required(ErrorMessage = "Add an interest.")]
        [MaxLength(100)]
        public string HobbyName { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");
        await LoadEntriesAsync(cv.CVId);
        return Page();
    }

    public async Task<IActionResult> OnPostAddCertificationAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!string.IsNullOrWhiteSpace(NewCertification.CertificateName))
        {
            _db.Certifications.Add(new Certification
            {
                CVId = cv.CVId,
                CertificateName = NewCertification.CertificateName.Trim(),
                IssuingOrganisation = NewCertification.IssuingOrganisation?.Trim(),
                IssueDate = NewCertification.IssueDate,
                CredentialUrl = NewCertification.CredentialUrl?.Trim()
            });
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/CertificationsHobbies", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteCertificationAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Certifications.FirstOrDefaultAsync(e => e.CertificationId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Certifications.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/CertificationsHobbies", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostAddHobbyAsync()
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        if (!string.IsNullOrWhiteSpace(NewHobby.HobbyName))
        {
            _db.Hobbies.Add(new Hobby { CVId = cv.CVId, HobbyName = NewHobby.HobbyName.Trim() });
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/CertificationsHobbies", new { cvId = cv.CVId });
    }

    public async Task<IActionResult> OnPostDeleteHobbyAsync(int entryId)
    {
        var cv = await LoadOwnedCvAsync();
        if (cv is null) return RedirectToPage("/Dashboard/Index");

        var entry = await _db.Hobbies.FirstOrDefaultAsync(e => e.HobbyId == entryId && e.CVId == cv.CVId);
        if (entry is not null)
        {
            _db.Hobbies.Remove(entry);
            cv.LastUpdated = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToPage("/Builder/CertificationsHobbies", new { cvId = cv.CVId });
    }

    private async Task<CV?> LoadOwnedCvAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.CVs.FirstOrDefaultAsync(c => c.CVId == CVId && c.UserId == userId);
    }

    private async Task LoadEntriesAsync(int cvId)
    {
        Certifications = await _db.Certifications.Where(c => c.CVId == cvId).OrderByDescending(c => c.CertificationId).ToListAsync();
        Hobbies = await _db.Hobbies.Where(h => h.CVId == cvId).OrderByDescending(h => h.HobbyId).ToListAsync();
    }
}
