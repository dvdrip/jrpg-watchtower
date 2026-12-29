using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace JrpgWatchtower.Infrastructure.Publishing;

public static partial class SubstackPostUrl
{
    // Any host is accepted because publications can use their own domain.
    public static bool TryGetPublicPost(string? url, [NotNullWhen(true)] out string? postUrl)
    {
        postUrl = null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var match = PublicPostPath().Match(uri.AbsolutePath);
        // Draft links have a GUID where a published post has its slug.
        if (!match.Success || Guid.TryParse(match.Groups["slug"].Value, out _))
        {
            return false;
        }

        postUrl = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return true;
    }

    [GeneratedRegex(@"\A/p/(?<slug>[A-Za-z0-9][A-Za-z0-9_-]*)/?\z")]
    private static partial Regex PublicPostPath();
}
