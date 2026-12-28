namespace My_Life_Admin.Services;

// The message is shown to the user.
public sealed class StorageLimitException(int maxMegabytes)
    : Exception($"There is not enough space for this file. You can store {maxMegabytes} MB in total. Delete a document and try again.");
