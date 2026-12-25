namespace My_Life_Admin.Services;

public static class TextLimit
{
    public static string Cut(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        // Half an emoji is not valid text, and PostgreSQL refuses to store it.
        return char.IsHighSurrogate(value[maxLength - 1]) ? value[..(maxLength - 1)] : value[..maxLength];
    }
}
