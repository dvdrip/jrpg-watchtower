using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using System.Net;
using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Extensions.Logging;
using System.Net.Http;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public sealed class RssNewsSourceProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<RssNewsSourceProvider> logger) : INewsSourceProvider
{
    private const int MaxFeedBytes = 10 * 1024 * 1024;

    public async Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
        Guid newsSourceId,
        string feedUrl,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(feedUrl, UriKind.Absolute, out var feedUri) ||
            (feedUri.Scheme != Uri.UriSchemeHttps && feedUri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("The feed URL must be an absolute HTTP(S) URL.");
        }

        var client = httpClientFactory.CreateClient("NewsFeeds");

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                // The client timeout ends at the headers, so this one also covers the body.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(client.Timeout);
                using var response = await client.GetAsync(
                    feedUri,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"Feed returned {(int)response.StatusCode} ({response.ReasonPhrase}).",
                        null,
                        response.StatusCode);
                }

                using var stream = await ReadBodyAsync(response.Content, timeout.Token);
                using var xmlReader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                });
                var feed = SyndicationFeed.Load(xmlReader);

                var items = feed.Items.Select(item =>
                {
                    // Atom feeds can have the text in the content instead of the summary.
                    var description = string.IsNullOrWhiteSpace(item.Summary?.Text)
                        ? (item.Content as TextSyndicationContent)?.Text
                        : item.Summary.Text;

                    return new DiscoveredNewsDto(
                        item.Title?.Text?.Trim() ?? NewsMetadataNormalizer.UntitledTitle,
                        description is null ? null : HtmlToText(description),
                        ReadLink(item, response.RequestMessage?.RequestUri ?? feedUri),
                        ReadPublishDate(item));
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
                exception is HttpRequestException or IOException or OperationCanceledException)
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

    private static async Task<MemoryStream> ReadBodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var body = await content.ReadAsStreamAsync(cancellationToken);
        var result = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (result.Length + read > MaxFeedBytes)
            {
                throw new InvalidDataException($"The feed is larger than {MaxFeedBytes} bytes.");
            }

            result.Write(buffer, 0, read);
        }

        result.Position = 0;
        return result;
    }

    private static string ReadLink(SyndicationItem item, Uri feedUri)
    {
        // An Atom link without a rel means the same as "alternate".
        foreach (var link in item.Links.Where(link => link.RelationshipType is null or "" or "alternate"))
        {
            // Without a link, an RSS item's guid shows up here. A relative one is not an address.
            var href = link.Uri?.OriginalString.Trim();
            if (string.IsNullOrEmpty(href) || (href == item.Id?.Trim() && !link.Uri!.IsAbsoluteUri))
            {
                continue;
            }

            // Links may be relative to xml:base, which may itself be relative to the feed.
            var baseUri = feedUri;
            if (link.BaseUri is not null && Uri.TryCreate(feedUri, link.BaseUri.OriginalString, out var xmlBase))
            {
                baseUri = xmlBase;
            }

            if (Uri.TryCreate(baseUri, href, out var address))
            {
                return address.ToString();
            }
        }

        return item.Id ?? string.Empty;
    }

    private static DateTimeOffset? ReadPublishDate(SyndicationItem item)
    {
        try
        {
            return item.PublishDate == default ? null : item.PublishDate;
        }
        catch (XmlException)
        {
            // The date is only parsed when it is read.
            return null;
        }
    }

    private static string HtmlToText(string html)
    {
        var text = Regex.Replace(html, "<[^>]*>", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        return WebUtility.HtmlDecode(text).Trim();
    }
}
