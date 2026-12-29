using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using System.ServiceModel.Syndication;
using System.Xml;
using Microsoft.Extensions.Logging;
using System.Net.Http;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public sealed class RssNewsSourceProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<RssNewsSourceProvider> logger) : INewsSourceProvider
{
    public async Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
        Guid newsSourceId,
        string feedUrl,
        CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient("NewsFeeds");

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var response = await client.GetAsync(feedUrl, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"Feed returned {(int)response.StatusCode} ({response.ReasonPhrase}).",
                        null,
                        response.StatusCode);
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var xmlReader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    Async = true
                });
                var feed = SyndicationFeed.Load(xmlReader);

                var items = feed.Items.Select(item =>
                {
                    var sourceUrl = item.Links
                        .FirstOrDefault(link => link.RelationshipType == "alternate")
                        ?.Uri.ToString()
                        ?? item.Id;

                    var description = item.Summary?.Text;
                    if (description is not null)
                    {
                        description = XmlEscape.Removal(description);
                    }

                    return new DiscoveredNewsDto(
                        item.Title?.Text?.Trim() ?? "(untitled)",
                        description?.Trim(),
                        sourceUrl,
                        item.PublishDate == default ? null : item.PublishDate);
                }).Where(item => !string.IsNullOrWhiteSpace(item.SourceUrl))
                    .ToArray();

                logger.LogInformation(
                    "Retrieved {ItemCount} RSS items from source {NewsSourceId}",
                    items.Length,
                    newsSourceId);
                return items;
            }
            catch (Exception exception) when (
                attempt < 3 &&
                !cancellationToken.IsCancellationRequested &&
                exception is HttpRequestException or TaskCanceledException)
            {
                var delay = TimeSpan.FromSeconds(attempt * 2);
                logger.LogWarning(
                    exception,
                    "RSS retrieval attempt {Attempt} failed for source {NewsSourceId}; retrying in {Delay}",
                    attempt,
                    newsSourceId,
                    delay);
                await Task.Delay(delay, cancellationToken);
            }
        }

        throw new InvalidOperationException($"RSS retrieval failed for source {newsSourceId}.");
    }
}

internal static class XmlEscape
{
    public static string Removal(string value)
    {
        return System.Text.RegularExpressions.Regex.Replace(
            value,
            "<[^>]*>",
            string.Empty,
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromSeconds(1)).Trim();
    }
}
