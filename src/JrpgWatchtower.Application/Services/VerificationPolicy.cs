using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.Services;

public static class VerificationPolicy
{
    public static VerificationDecision Evaluate(
        StoryResearchResponse research,
        IReadOnlyCollection<TrustedSourceDto> trustedSources)
    {
        AiResponseValidator.ValidateResearch(research);
        ArgumentNullException.ThrowIfNull(trustedSources);

        if (research.IsRumor)
        {
            return new(VerificationStatus.Rejected, "Rumors are not eligible for automatic publishing.");
        }

        if (research.HasMaterialContradiction)
        {
            return new(VerificationStatus.Contradictory, "Research found materially contradictory evidence.");
        }

        var confirmedClaims = research.Claims.Where(claim => claim.IsConfirmed).ToArray();
        if (confirmedClaims.Length == 0)
        {
            return new(VerificationStatus.Rejected, "Research did not establish any confirmed factual claims.");
        }

        var reportedSourceUrls = research.Sources
            .Select(source => NormalizeSourceUrl(source.Url))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var trustedSourcesByUrl = trustedSources
            .Where(source =>
                Enum.IsDefined(source.Reliability) &&
                reportedSourceUrls.Contains(NormalizeSourceUrl(source.Url)))
            .GroupBy(source => NormalizeSourceUrl(source.Url), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        if (!trustedSourcesByUrl.Values.Any(source => source.IsPrimarySource))
        {
            return new(VerificationStatus.Rejected, "The original source could not be verified against a configured news source.");
        }

        foreach (var claim in confirmedClaims)
        {
            var citedSources = claim.SupportingSourceUrls
                .Select(NormalizeSourceUrl)
                .Where(trustedSourcesByUrl.ContainsKey)
                .Select(url => trustedSourcesByUrl[url])
                .ToArray();

            var hasOfficialConfirmation = citedSources.Any(source =>
                source.Reliability == ReliabilityLevel.Official && source.IsPrimarySource);
            var independentReputableSources = citedSources
                .Where(source =>
                    source.Reliability >= ReliabilityLevel.High &&
                    source.IsIndependentConfirmation)
                .Select(source => new Uri(source.Url).IdnHost)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            if (!hasOfficialConfirmation && independentReputableSources < 2)
            {
                return new(
                    VerificationStatus.Rejected,
                    "Each confirmed claim needs an official primary source or two independent reputable sources.");
            }
        }

        return new(VerificationStatus.Verified, "All confirmed claims meet the evidence requirements.");
    }

    internal static string NormalizeSourceUrl(string value)
    {
        var uri = new Uri(value);
        var path = uri.AbsolutePath.TrimEnd('/');
        return $"{uri.Scheme.ToLowerInvariant()}://{uri.IdnHost.ToLowerInvariant()}{(path.Length == 0 ? "/" : path)}";
    }
}
