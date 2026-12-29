namespace JrpgWatchtower.Application.Interfaces;

// Only for failures before the final publish step. Any other exception means the post may be public.
public sealed class ArticleNotPublishedException(string message, Exception? innerException = null)
    : Exception(message, innerException);
