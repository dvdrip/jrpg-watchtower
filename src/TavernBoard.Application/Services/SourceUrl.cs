using System.Globalization;

namespace TavernBoard.Application.Services;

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
}
