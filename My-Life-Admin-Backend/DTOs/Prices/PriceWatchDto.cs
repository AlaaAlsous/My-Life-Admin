namespace My_Life_Admin.DTOs.Prices;

public class PriceWatchDto
{
    public int Id { get; set; }

    public string Url { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public string? Currency { get; set; }

    public decimal? PreviousPrice { get; set; }

    public DateTime? PriceChangedAt { get; set; }

    public DateTime CheckedAt { get; set; }

    public string? LastError { get; set; }
}
