using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public static class NewsMetadataNormalizer
{
    public const string UntitledTitle = "(untitled)";

    private const int MinimumDistinctiveDescriptionLength = 80;

    private static readonly HashSet<string> TrackingParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_term",
        "utm_content",
        "fbclid",
        "gclid",
        "mc_cid",
        "mc_eid"
    };

    public static string NormalizeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException("The source URL must be an absolute HTTP(S) URL.", nameof(url));
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (string.IsNullOrEmpty(path))
        {
            path = "/";
        }

        var queryPairs = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(pair => !TrackingParameters.Contains(pair[0]))
            .OrderBy(pair => pair[0], StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Length == 2
                ? $"{pair[0]}={Uri.EscapeDataString(Uri.UnescapeDataString(pair[1]))}"
                : pair[0]);

        var query = string.Join("&", queryPairs);
        var scheme = uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            ? Uri.UriSchemeHttps
            : uri.Scheme.ToLowerInvariant();
        var host = uri.IdnHost.ToLowerInvariant();
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port.ToString(CultureInfo.InvariantCulture)}";
        return $"{scheme}://{host}{port}{path}{(query.Length > 0 ? $"?{query}" : "")}";
    }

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
