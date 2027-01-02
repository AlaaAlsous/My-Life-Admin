namespace My_Life_Admin.Models;

public class PriceWatch
{
    public const int MaxUrlLength = 2000;

    public int Id { get; set; }

    public int UserId { get; set; }

    public required string Url { get; set; }

    public required string Title { get; set; }

    public decimal Price { get; set; }

    public string? Currency { get; set; }

    public decimal? PreviousPrice { get; set; }

    public DateTime? PriceChangedAt { get; set; }

    // The price the user knows about: the first one, or the one in the latest email.
    public decimal NotifiedPrice { get; set; }

    // When to send (or try again to send) an email about the price. Null when there is nothing to tell.
    public DateTime? NotifyAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime CheckedAt { get; set; }

    public DateTime NextCheckAt { get; set; }

    public string? LastError { get; set; }

    public User User { get; set; } = null!;
}
