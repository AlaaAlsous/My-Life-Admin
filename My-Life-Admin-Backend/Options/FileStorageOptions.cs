namespace My_Life_Admin.Options;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";
    public string LocalRootPath { get; set; } = "uploads";
    public string? ConnectionString { get; set; }
    public string? ContainerName { get; set; }
    public int MaxMegabytesPerUser { get; set; } = 50;
    public int MaxMegabytesTotal { get; set; } = 5120;
}
