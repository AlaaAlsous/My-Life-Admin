namespace My_Life_Admin.Options;

public sealed class RegistrationOptions
{
    public const string SectionName = "Registration";

    public string? Code { get; set; }

    public bool CodeRequired => !string.IsNullOrWhiteSpace(Code);
}
