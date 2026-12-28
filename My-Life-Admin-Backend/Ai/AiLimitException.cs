namespace My_Life_Admin.Ai;

// The message is shown to the user.
public sealed class AiLimitException(string message, Exception? innerException = null)
    : AiServiceException(message, innerException)
{
    public const string ProviderBusyMessage =
        "The AI service has too many requests right now. Wait a minute and try again. " +
        "If that does not help, try again tomorrow.";

    public const string PausedMessage = "The AI assistant is paused right now. Try again later.";

    public const string AppLimitMessage =
        "Today's AI requests for the whole app are used up. Try again tomorrow.";

    public static string UserLimitMessage(int limit) =>
        $"You have used your {limit} AI requests for today. Try again tomorrow.";
}
