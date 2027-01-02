namespace My_Life_Admin.Prices;

public sealed record PriceReading(string Title, decimal Price, string? Currency, bool IsRedirected = false);
