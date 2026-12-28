namespace My_Life_Admin.Models;

public class AppSettings
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;

    // One of the values in RegistrationMode.
    public string Registration { get; set; } = RegistrationMode.Closed;

    public long StoragePerUserBytes { get; set; }
    public long StorageTotalBytes { get; set; }
    public int AiPerUser { get; set; }
    public int AiTotal { get; set; }
    public bool AiPaused { get; set; }
}

public static class RegistrationMode
{
    public const string Open = "open";
    public const string Code = "code";
    public const string Closed = "closed";

    public static bool IsValid(string? value) => value is Open or Code or Closed;
}
