using System.Security.Cryptography;
using System.Text;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public static class NewsMetadataNormalizer
{
    public const string UntitledTitle = "(untitled)";

    private const int MinimumDistinctiveDescriptionLength = 80;

    public static string NormalizeUrl(string url) => SourceUrl.Normalize(url);

    public static string ComputeContentHash(string title, string? description, string normalizedUrl)
    {
        var normalizedTitle = NormalizeText(title);
        var normalizedDescription = NormalizeText(description);

        // Unrelated stories can share a short or generic text, so those also need the same URL.
        var isDistinctive = normalizedTitle.Length > 0 &&
                            normalizedTitle != UntitledTitle &&
                            normalizedDescription.Length >= MinimumDistinctiveDescriptionLength;
        var canonical = isDistinctive
            ? string.Join('\n', normalizedTitle, normalizedDescription)
            : string.Join('\n', normalizedUrl.Trim(), normalizedTitle, normalizedDescription);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeText(string? value)
    {
        return string.Join(' ',
            (value ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Trim()));
    }
}
