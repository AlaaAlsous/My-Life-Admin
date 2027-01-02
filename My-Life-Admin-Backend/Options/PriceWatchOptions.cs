namespace My_Life_Admin.Options;

public sealed class PriceWatchOptions
{
    public const string SectionName = "PriceWatch";

    public int CheckIntervalHours { get; set; } = 6;
    public int MaxPerUser { get; set; } = 20;

    // Lets the browser tests use a shop on this computer. Only has an effect in Development.
    public bool AllowLocalAddresses { get; set; }

    public TimeSpan CheckInterval => TimeSpan.FromHours(Math.Max(1, CheckIntervalHours));
}
