using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

// A message from a user to the site's admin — bug reports, ideas, praise.
// Users write it on /Feedback; admins read and manage it on /Admin/Feedback.
public class Feedback
{
    public int FeedbackId { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    // "Bug" | "Idea" | "Praise" | "Other" — enforced by a dropdown in the UI
    [Required, MaxLength(30)]
    public string Category { get; set; } = "Other";

    [Required, MaxLength(2000)]
    public string Message { get; set; } = string.Empty;

    // "New" until an admin marks it read — drives the badge on the admin side
    [Required, MaxLength(10)]
    public string Status { get; set; } = "New";

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
