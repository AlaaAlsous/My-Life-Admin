namespace My_Life_Admin.Options;

public sealed class LocalOcrOptions
{
    public const string SectionName = "LocalOcr";

    public bool Enabled { get; set; }
    public string Languages { get; set; } = "swe+eng";
}
