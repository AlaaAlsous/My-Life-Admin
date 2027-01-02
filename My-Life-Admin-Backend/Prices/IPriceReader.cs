namespace My_Life_Admin.Prices;

public interface IPriceReader
{
    Task<PriceReading> ReadAsync(string url, CancellationToken cancellationToken);
}
