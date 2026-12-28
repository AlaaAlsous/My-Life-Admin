namespace My_Life_Admin.Services;

// The message is shown to the user.
public sealed class StorageLimitException(string message) : Exception(message)
{
    public const string AppLimitMessage =
        "The app's storage is full, so no new files can be saved right now. Your saved documents still work.";

    public static string UserLimitMessage(long maxMegabytes) =>
        $"There is not enough space for this file. You can store {maxMegabytes} MB in total. " +
        "Delete a document and try again.";
}
