namespace My_Life_Admin.Prices;

// The message is shown to the user.
public sealed class PriceReadException(string message, Exception? innerException = null)
    : Exception(message, innerException);
