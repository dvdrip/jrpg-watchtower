using System.Globalization;

namespace JrpgWatchtower.Application.Services;

public static class SourceUrl
{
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

    private static readonly string[] EscapedPathCharacters = ["%2e", "%2f", "%5c"];

    public static string Normalize(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException("The source URL must be an absolute HTTP(S) URL.", nameof(url));
        }

        string host;
        try
        {
            // IdnHost drops the brackets of an IPv6 address.
            host = (uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost).ToLowerInvariant();
        }
        catch (UriFormatException exception)
        {
            throw new ArgumentException("The source URL has an invalid host.", nameof(url), exception);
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
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port.ToString(CultureInfo.InvariantCulture)}";
        return $"{uri.Scheme}://{host}{port}{path}{(query.Length > 0 ? $"?{query}" : "")}";
    }

    public static bool IsWithinSite(string url, string websiteUrl)
    {
        if (!TryNormalize(url, out var normalizedUrl) || !TryNormalize(websiteUrl, out var normalizedSite))
        {
            return false;
        }

        var page = new Uri(normalizedUrl);
        var site = new Uri(normalizedSite);
        if (page.IdnHost != site.IdnHost)
        {
            return false;
        }

        var sitePath = Uri.UnescapeDataString(site.AbsolutePath).TrimEnd('/');
        if (sitePath.Length == 0)
        {
            return true;
        }

        // Some servers decode the path again after matching it.
        var pagePath = Uri.UnescapeDataString(page.AbsolutePath).Replace('\\', '/');
        return !pagePath.Split('/').Contains("..") &&
               !EscapedPathCharacters.Any(escaped => pagePath.Contains(escaped, StringComparison.OrdinalIgnoreCase)) &&
               (pagePath + "/").StartsWith(sitePath + "/", StringComparison.Ordinal);
    }

    public static bool TryNormalize(string? url, out string normalizedUrl)
    {
        try
        {
            normalizedUrl = Normalize(url ?? string.Empty);
            return true;
        }
        catch (ArgumentException)
        {
            normalizedUrl = string.Empty;
            return false;
        }
    }
}
