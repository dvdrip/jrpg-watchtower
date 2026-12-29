using System.Security.Cryptography;
using System.Text;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public static class NewsMetadataNormalizer
{
    public static string NormalizeUrl(string url) => SourceUrl.Normalize(url);

    public static string ComputeContentHash(string title, string? description, string normalizedUrl)
    {
        var canonical = string.Join('\n',
            normalizedUrl.Trim(),
            NormalizeText(title),
            NormalizeText(description));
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
