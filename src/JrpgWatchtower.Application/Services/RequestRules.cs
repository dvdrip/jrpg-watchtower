using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace JrpgWatchtower.Application.Services;

public static class RequestRules
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 4000;
    public const int MaxUrlLength = 2048;

    // Matches the database collation, which also ignores kana type and width.
    public static StringComparer TermComparer { get; } = StringComparer.Create(
        CultureInfo.InvariantCulture,
        CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth);

    public static IReadOnlyList<string> NormalizeTerms(IEnumerable<string?> terms) =>
        terms.Select(term => term!.Trim()).Distinct(TermComparer).ToArray();

    internal static IEnumerable<ValidationResult> CheckText(string? value, string member, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [new ValidationResult("The value must not be empty.", [member])];
        }

        return CheckLength(value, member, maxLength);
    }

    internal static IEnumerable<ValidationResult> CheckLength(string? value, string member, int maxLength)
    {
        if (value?.Trim().Length > maxLength)
        {
            yield return new ValidationResult($"The value must be at most {maxLength} characters.", [member]);
        }
    }

    internal static IEnumerable<ValidationResult> CheckTerms(IReadOnlyList<string?>? terms, string member) =>
        (terms ?? []).SelectMany((term, index) => CheckText(term, $"{member}[{index}]", MaxNameLength));

    internal static IEnumerable<ValidationResult> CheckUrl(string? value, string member)
    {
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return [new ValidationResult("The value must be an absolute HTTP(S) URL.", [member])];
        }

        return CheckLength(value, member, MaxUrlLength);
    }
}
