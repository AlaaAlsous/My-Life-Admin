namespace My_Life_Admin.Models;

public class Invite
{
    public const int MaxNoteLength = 60;

    public Guid Id { get; set; }
    public byte[] CodeHash { get; set; } = [];
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
