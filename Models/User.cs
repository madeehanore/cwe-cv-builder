using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class User
{
    public int UserId { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    // Stores a PBKDF2 hash (via ASP.NET Core's PasswordHasher), never plain text
    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    // "User" | "Admin" — admins get the /Admin area for support and oversight.
    // The admin account is seeded at startup (see Program.cs), never via Register.
    [Required, MaxLength(20)]
    public string Role { get; set; } = "User";

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    // Password reset — no email service is configured for this project.
    // A user's "Forgot password" submission stamps PasswordResetRequestedAt;
    // an admin then generates the token/link from the Admin → Users page and
    // sends it to the person, which clears the request.
    public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetTokenExpiry { get; set; }
    public DateTime? PasswordResetRequestedAt { get; set; }

    public ICollection<CV> CVs { get; set; } = new List<CV>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
}
