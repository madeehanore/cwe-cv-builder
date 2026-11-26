using System.ComponentModel.DataAnnotations;

namespace CWE.Models;

public class Hobby
{
    public int HobbyId { get; set; }

    public int CVId { get; set; }
    public CV? CV { get; set; }

    [Required, MaxLength(100)]
    public string HobbyName { get; set; } = string.Empty;
}
